namespace FShot.Platform.Linux.Lifecycle

open System
open System.IO
open System.Net.Sockets
open System.Runtime.InteropServices
open System.Text
open System.Text.Json
open System.Threading
open FShot.Platform.Abstractions.Lifecycle

/// Single-instance & IPC bằng Unix Domain Socket `<RuntimeDir>/fshot.sock` (quyền 0600).
/// Xem tài liệu 04_03_UnixSocketSingleInstance.md.
type UnixSocketSingleInstanceService(runtimeDir: string) =

    let socketPath = Path.Combine(runtimeDir, "fshot.sock")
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
            if File.Exists(socketPath) then File.Delete(socketPath)
        with _ -> ()

    /// Bind socket làm daemon; đặt quyền 0600 ngay sau Bind.
    let tryBind () : Result<Socket, SocketError> =
        let socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified)
        try
            let dir = Path.GetDirectoryName(socketPath)
            if not (String.IsNullOrEmpty dir) && not (Directory.Exists dir) then
                Directory.CreateDirectory(dir) |> ignore
            socket.Bind(UnixDomainSocketEndPoint(socketPath))
            socket.Listen(16)
            try
                File.SetUnixFileMode(socketPath, UnixFileMode.UserRead ||| UnixFileMode.UserWrite)
            with _ -> ()
            Ok socket
        with
        | :? SocketException as ex ->
            socket.Dispose()
            Error ex.SocketErrorCode
        | _ ->
            socket.Dispose()
            Error SocketError.Fault

    /// Thử Connect với timeout (ms). Trả về client socket nếu thành công.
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

    /// Gửi IpcMessage JSON (kèm \n) sang daemon, rồi đóng chiều gửi.
    let forward (client: Socket) (args: string[]) (workingDirectory: string) =
        try
            let msg =
                { Arguments = args; Timestamp = DateTime.UtcNow; WorkingDirectory = Some workingDirectory }
            let json = serialize msg + "\n"
            let bytes = Encoding.UTF8.GetBytes(json)
            client.Send(bytes) |> ignore
            client.Shutdown(SocketShutdown.Send)
            client.Close()
        with _ ->
            ()

    /// Vòng lặp Accept bất đồng bộ; đọc tối đa 64 KB mỗi kết nối.
    let startAcceptLoop (server: Socket) (cancellationToken: CancellationToken) (onCommand: IpcMessage -> unit) =
        let loop =
            async {
                while not cancellationToken.IsCancellationRequested do
                    try
                        let! client = server.AcceptAsync(cancellationToken).AsTask() |> Async.AwaitTask
                        use stream = new NetworkStream(client)
                        use reader = new StreamReader(stream, Encoding.UTF8)
                        let! json = reader.ReadToEndAsync() |> Async.AwaitTask
                        let json = json.Trim()
                        if json.Length > 0 && json.Length <= 65536 then
                            deserialize json |> Option.iter onCommand
                    with
                    | :? OperationCanceledException -> ()
                    | _ -> do! Async.Sleep 50
            }
        Async.Start(loop, cancellationToken)

    /// Đăng ký dọn dẹp socket khi nhận SIGTERM / SIGINT.
    member private this.registerSignalHandlers () =
        try
            let cleanup (_: PosixSignalContext) = this.Dispose()
            let regTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Action<PosixSignalContext>(cleanup))
            let regInt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Action<PosixSignalContext>(cleanup))
            signalRegistrations <- [ regTerm; regInt ]
        with _ -> ()

    interface ISingleInstanceService with
        member this.Enforce(args, allowMultiple, cancellationToken, onCommandReceived) =
            if allowMultiple || disposed then
                SingleInstanceResult.MultipleAllowed
            else
                match tryBind () with
                | Ok server ->
                    serverSocket <- Some server
                    let cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
                    acceptCts <- Some cts
                    startAcceptLoop server cts.Token onCommandReceived
                    this.registerSignalHandlers ()
                    SingleInstanceResult.FirstInstance(this)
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
                            serverSocket <- Some server
                            let cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
                            acceptCts <- Some cts
                            startAcceptLoop server cts.Token onCommandReceived
                            this.registerSignalHandlers ()
                            SingleInstanceResult.FirstInstance(this)
                        | Error _ -> SingleInstanceResult.MultipleAllowed
                    | Error _ -> SingleInstanceResult.MultipleAllowed
                | Error _ -> SingleInstanceResult.MultipleAllowed

    member this.Dispose () =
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
