module FShot.Platform.Linux.Tests.UnixSocketSingleInstanceTests

open System
open System.IO
open System.Net.Sockets
open System.Threading
open FShot.Platform.Abstractions.Lifecycle
open FShot.Platform.Linux.Lifecycle
open Xunit

let private newRuntimeDir () =
    let dir = Path.Combine(Path.GetTempPath(), "fshot_test_" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory(dir) |> ignore
    dir

let private cleanupRuntimeDir (dir: string) =
    try
        if Directory.Exists dir then Directory.Delete(dir, true)
    with _ -> ()

let private waitUntil (timeoutMs: int) (condition: unit -> bool) =
    let sw = System.Diagnostics.Stopwatch.StartNew()
    while sw.ElapsedMilliseconds < int64 timeoutMs && not (condition()) do
        Thread.Sleep(10)
    condition()

[<Fact>]
let ``First instance thành daemon; second chuyển tiếp lệnh`` () =
    let dir = newRuntimeDir ()
    try
        use first = new UnixSocketSingleInstanceService(dir)
        use cts = new CancellationTokenSource()
        let received = ResizeArray<IpcMessage>()

        let r1 = (first :> ISingleInstanceService).Enforce([| "gui" |], false, cts.Token, fun m -> received.Add m)
        match r1 with
        | SingleInstanceResult.FirstInstance _ -> ()
        | _ -> Assert.Fail("Expected FirstInstance")

        use second = new UnixSocketSingleInstanceService(dir)
        let r2 = (second :> ISingleInstanceService).Enforce([| "gui"; "-d"; "500" |], false, cts.Token, fun _ -> ())
        match r2 with
        | SingleInstanceResult.SecondaryInstanceForwarded -> ()
        | _ -> Assert.Fail("Expected SecondaryInstanceForwarded")

        Assert.True(waitUntil 2000 (fun () -> received.Count > 0), "Daemon không nhận được lệnh chuyển tiếp")
        Assert.Equal<string[]>([| "gui"; "-d"; "500" |], received.[0].Arguments)
        Assert.Equal(Some Environment.CurrentDirectory, received.[0].WorkingDirectory)
    finally
        cleanupRuntimeDir dir

[<Fact>]
let ``allow-multiple trả về MultipleAllowed`` () =
    let dir = newRuntimeDir ()
    try
        use service = new UnixSocketSingleInstanceService(dir)
        use cts = new CancellationTokenSource()
        let result = (service :> ISingleInstanceService).Enforce([| "gui" |], true, cts.Token, fun _ -> ())
        match result with
        | SingleInstanceResult.MultipleAllowed -> ()
        | _ -> Assert.Fail("Expected MultipleAllowed")
    finally
        cleanupRuntimeDir dir

[<Fact>]
let ``Stale socket được phục hồi thành FirstInstance`` () =
    let dir = newRuntimeDir ()
    let mutable orphan: Socket = null
    try
        let socketPath = Path.Combine(dir, "fshot.sock")
        // Tạo socket mồ côi: bind nhưng KHÔNG listen (mô phỏng daemon crash để lại file).
        let s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified)
        s.Bind(UnixDomainSocketEndPoint(socketPath))
        orphan <- s // giữ mở để file .sock tồn tại mà không có listener
        Assert.True(File.Exists(socketPath))

        use service = new UnixSocketSingleInstanceService(dir)
        use cts = new CancellationTokenSource()
        let result = (service :> ISingleInstanceService).Enforce([| "gui" |], false, cts.Token, fun _ -> ())
        match result with
        | SingleInstanceResult.FirstInstance _ -> ()
        | _ -> Assert.Fail("Expected FirstInstance after stale socket recovery")
    finally
        if not (isNull orphan) then
            try orphan.Dispose() with _ -> ()
        cleanupRuntimeDir dir
