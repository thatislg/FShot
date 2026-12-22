namespace FShot.Platform.MacOS.Lifecycle

open System
open System.IO
open System.Net.Sockets
open System.Runtime.InteropServices
open System.Text
open System.Text.Json
open System.Threading
open FShot.Platform.Abstractions.Lifecycle

module private NativeLibSystem =
    [<DllImport("/usr/lib/libSystem.B.dylib", CallingConvention = CallingConvention.Cdecl)>]
    extern uint32 geteuid()

/// Các hàm thuần phân giải đường dẫn Unix Domain Socket tuân thủ giới hạn `sun_path` 104 byte trên macOS.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 2.
module MacSingleInstancePaths =

    /// Ngưỡng an toàn UTF-8 byte (chừa biên dưới giới hạn `sun_path` = 104 byte của BSD kernel).
    [<Literal>]
    let MaxSunPathSafeBytes = 96

    let currentUid () : uint32 =
        try NativeLibSystem.geteuid()
        with _ -> 0u

    /// Nếu `<runtimeDir>/fshot.sock` vượt quá 96 byte UTF-8, tự động fallback về `/tmp/fshot-<uid>.sock`.
    let resolveSocketPath (runtimeDir: string) (uid: uint32) : string =
        let candidate =
            if String.IsNullOrWhiteSpace runtimeDir then
                sprintf "/tmp/fshot-%d.sock" uid
            else
                Path.Combine(runtimeDir, "fshot.sock")

        if Encoding.UTF8.GetByteCount(candidate) <= MaxSunPathSafeBytes then
            candidate
        else
            sprintf "/tmp/fshot-%d.sock" uid

/// Single-instance & IPC trên macOS bằng Unix Domain Socket + JSON `IpcMessage`.
/// Xử lý giới hạn `sun_path` ≤ 104 byte, quyền `0700`/`0600` và phục hồi stale socket sau crash.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 2.
type MacSingleInstanceService(runtimeDir: string, uid: uint32) =

    let socketPath = MacSingleInstancePaths.resolveSocketPath runtimeDir uid
    let mutable serverSocket: Socket option = None
    let mutable acceptCts: CancellationTokenSource option = None
    let mutable signalRegistrations: PosixSignalRegistration list = []
    let mutable disposed = false

    let serialize (msg: IpcMessage) = JsonSerializer.Serialize(msg)

    let deserialize (json: string) =
        try Some(JsonSerializer.Deserialize<IpcMessage>(json))
        with _ -> None

    let deleteSocket () =
        try
            if File.Exists(socketPath) then
                File.Delete(socketPath)
        with _ ->
            ()

    let isSharedTempDir (dir: string) =
        let normalized = dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        normalized.Equals("/tmp", StringComparison.Ordinal)
        || normalized.Equals("/private/tmp", StringComparison.Ordinal)

    let ensureSocketDirectory () =
        let dir = Path.GetDirectoryName(socketPath)
        if not (String.IsNullOrEmpty dir) && not (isSharedTempDir dir) then
            if not (Directory.Exists dir) then
                Directory.CreateDirectory(dir) |> ignore
            try
                File.SetUnixFileMode(
                    dir,
                    UnixFileMode.UserRead ||| UnixFileMode.UserWrite ||| UnixFileMode.UserExecute
                )
            with _ ->
                ()

    /// Bind socket làm daemon; đặt quyền thư mục `0700` (nếu không phải `/tmp`) và file socket `0600`.
    let tryBind () : Result<Socket, SocketError> =
        let socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified)
        try
            ensureSocketDirectory ()
            socket.Bind(UnixDomainSocketEndPoint(socketPath))
            socket.Listen(16)
            try
                File.SetUnixFileMode(socketPath, UnixFileMode.UserRead ||| UnixFileMode.UserWrite)
            with _ ->
                ()
            Ok socket
        with
        | :? SocketException as ex ->
            socket.Dispose()
            Error ex.SocketErrorCode
        | _ ->
            socket.Dispose()
            Error SocketError.Fault

    /// Thử Connect với timeout (ms).
    let tryConnect (timeoutMs: int) : Result<Socket, SocketError> =
        let socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified)
        try
            use cts = new CancellationTokenSource(timeoutMs)
            socket.ConnectAsync(UnixDomainSocketEndPoint(socketPath), cts.Token).GetAwaiter().GetResult()
            Ok socket
        with
        | :? SocketException as ex ->
            socket.Dispose()
            Error ex.SocketErrorCode
        | :? OperationCanceledException ->
            socket.Dispose()
            Error SocketError.TimedOut
        | _ ->
            socket.Dispose()
            Error SocketError.Fault

    /// Gửi `IpcMessage` JSON (kèm `\n`) sang daemon, rồi đóng chiều gửi.
    let forward (client: Socket) (args: string[]) (workingDirectory: string) =
        try
            let msg =
                {
                  Arguments = args
                  Timestamp = DateTime.UtcNow
                  WorkingDirectory = Some workingDirectory
                }
            let bytes = Encoding.UTF8.GetBytes(serialize msg + "\n")
            client.Send(bytes) |> ignore
            client.Shutdown(SocketShutdown.Send)
            client.Close()
            client.Dispose()
        with _ ->
            try client.Dispose() with _ -> ()

    /// Vòng lặp Accept bất đồng bộ; đọc tối đa 64 KB mỗi kết nối.
    let startAcceptLoop (server: Socket) (cancellationToken: CancellationToken) (onCommand: IpcMessage -> unit) =
        let loop =
            async {
                while not cancellationToken.IsCancellationRequested do
                    try
                        let! client = server.AcceptAsync(cancellationToken).AsTask() |> Async.AwaitTask
                        use stream = new NetworkStream(client, ownsSocket = true)
                        use reader = new StreamReader(stream, Encoding.UTF8)
                        let! json = reader.ReadToEndAsync() |> Async.AwaitTask
                        let trimmed = json.Trim()
                        if trimmed.Length > 0 && trimmed.Length <= 65536 then
                            deserialize trimmed |> Option.iter onCommand
                    with
                    | :? OperationCanceledException -> ()
                    | _ ->
                        if not cancellationToken.IsCancellationRequested then
                            do! Async.Sleep 50
            }
        Async.Start(loop, cancellationToken)

    member private this.registerSignalHandlers () =
        try
            let cleanup (_: PosixSignalContext) = this.Dispose()
            let regTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Action<PosixSignalContext>(cleanup))
            let regInt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Action<PosixSignalContext>(cleanup))
            signalRegistrations <- [ regTerm; regInt ]
        with _ ->
            ()

    member private this.startServer (server: Socket) (cancellationToken: CancellationToken) (onCommandReceived: IpcMessage -> unit) =
        serverSocket <- Some server
        let cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
        acceptCts <- Some cts
        startAcceptLoop server cts.Token onCommandReceived
        this.registerSignalHandlers ()
        SingleInstanceResult.FirstInstance(this)

    new(runtimeDir: string) =
        new MacSingleInstanceService(runtimeDir, MacSingleInstancePaths.currentUid ())

    /// Đường dẫn socket thực tế sau khi áp dụng kiểm tra giới hạn `sun_path` 104 byte.
    member _.SocketPath: string = socketPath

    interface ISingleInstanceService with
        member this.Enforce(args, allowMultiple, cancellationToken, onCommandReceived) =
            if allowMultiple || disposed then
                SingleInstanceResult.MultipleAllowed
            else
                match tryBind () with
                | Ok server ->
                    this.startServer server cancellationToken onCommandReceived
                | Error SocketError.AddressAlreadyInUse ->
                    match tryConnect 500 with
                    | Ok client ->
                        forward client args Environment.CurrentDirectory
                        SingleInstanceResult.SecondaryInstanceForwarded
                    | Error SocketError.ConnectionRefused ->
                        // Socket mồ côi (daemon cũ crash): xóa và Bind lại làm daemon mới.
                        deleteSocket ()
                        match tryBind () with
                        | Ok server ->
                            this.startServer server cancellationToken onCommandReceived
                        | Error _ ->
                            SingleInstanceResult.MultipleAllowed
                    | Error _ ->
                        SingleInstanceResult.MultipleAllowed
                | Error _ ->
                    SingleInstanceResult.MultipleAllowed

    member this.Dispose() =
        if not disposed then
            disposed <- true
            acceptCts |> Option.iter (fun c ->
                try c.Cancel() with _ -> ()
                try c.Dispose() with _ -> ())
            acceptCts <- None
            serverSocket |> Option.iter (fun s ->
                try s.Close() with _ -> ()
                try s.Dispose() with _ -> ())
            serverSocket <- None
            deleteSocket ()
            signalRegistrations |> List.iter (fun r -> try r.Dispose() with _ -> ())
            signalRegistrations <- []

    interface IDisposable with
        member this.Dispose() = this.Dispose()
