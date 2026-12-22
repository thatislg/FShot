module FShot.Platform.MacOS.Tests.MacSingleInstanceServiceTests

open System
open System.IO
open System.Net.Sockets
open System.Text
open System.Threading
open Xunit
open FShot.Platform.Abstractions.Lifecycle
open FShot.Platform.MacOS.Lifecycle

let private createShortTempDir () =
    let dir = Path.Combine("/tmp", "fs-" + Guid.NewGuid().ToString("N").Substring(0, 8))
    Directory.CreateDirectory(dir) |> ignore
    dir

[<Fact>]
let ``resolveSocketPath falls back to /tmp/fshot-uid.sock when runtimeDir exceeds 96 UTF-8 bytes`` () =
    let shortDir = "/tmp/fshot-short"
    Assert.Equal("/tmp/fshot-short/fshot.sock", MacSingleInstancePaths.resolveSocketPath shortDir 501u)

    let longDir = "/var/folders/xx/" + String('a', 95) + "/T/fshot"
    let candidate = Path.Combine(longDir, "fshot.sock")
    Assert.True(Encoding.UTF8.GetByteCount(candidate) > MacSingleInstancePaths.MaxSunPathSafeBytes)

    let resolved = MacSingleInstancePaths.resolveSocketPath longDir 501u
    Assert.Equal("/tmp/fshot-501.sock", resolved)
    Assert.True(Encoding.UTF8.GetByteCount(resolved) < 30)

[<Fact>]
let ``Enforce forwards command from second instance to first instance with WorkingDirectory`` () =
    let dir = createShortTempDir ()
    try
        use cts = new CancellationTokenSource()
        let received = new ManualResetEventSlim(false)
        let mutable captured: IpcMessage option = None

        use first = new MacSingleInstanceService(dir, 999001u)
        let firstResult =
            (first :> ISingleInstanceService).Enforce(
                [| "daemon" |],
                false,
                cts.Token,
                fun msg ->
                    captured <- Some msg
                    received.Set()
            )

        match firstResult with
        | SingleInstanceResult.FirstInstance _ -> ()
        | other -> Assert.Fail($"Expected FirstInstance, got {other}")

        // Verify socket file permissions 0600 and directory permissions 0700
        let socketMode = File.GetUnixFileMode(first.SocketPath)
        Assert.Equal(UnixFileMode.UserRead ||| UnixFileMode.UserWrite, socketMode)
        let dirMode = File.GetUnixFileMode(dir)
        Assert.Equal(UnixFileMode.UserRead ||| UnixFileMode.UserWrite ||| UnixFileMode.UserExecute, dirMode)

        use second = new MacSingleInstanceService(dir, 999001u)
        let secondResult =
            (second :> ISingleInstanceService).Enforce(
                [| "full"; "-c" |],
                false,
                cts.Token,
                fun _ -> ()
            )

        Assert.Equal(SingleInstanceResult.SecondaryInstanceForwarded, secondResult)
        Assert.True(received.Wait(TimeSpan.FromSeconds(3.0)), "Timed out waiting for forwarded IPC message")

        match captured with
        | Some msg ->
            Assert.Equal<string[]>([| "full"; "-c" |], msg.Arguments)
            Assert.Equal(Some Environment.CurrentDirectory, msg.WorkingDirectory)
        | None -> Assert.Fail("Expected captured IpcMessage")

        cts.Cancel()
        first.Dispose()
        Assert.False(File.Exists(first.SocketPath))
    finally
        if Directory.Exists(dir) then
            Directory.Delete(dir, true)

[<Fact>]
let ``Enforce returns MultipleAllowed when allowMultiple is true`` () =
    let dir = createShortTempDir ()
    try
        use cts = new CancellationTokenSource()
        use svc = new MacSingleInstanceService(dir, 999002u)
        let result = (svc :> ISingleInstanceService).Enforce([| "gui" |], true, cts.Token, fun _ -> ())
        Assert.Equal(SingleInstanceResult.MultipleAllowed, result)
        Assert.False(File.Exists(svc.SocketPath))
    finally
        if Directory.Exists(dir) then
            Directory.Delete(dir, true)

[<Fact>]
let ``Enforce recovers stale socket after simulated crash`` () =
    let dir = createShortTempDir ()
    try
        let socketPath = Path.Combine(dir, "fshot.sock")
        let backupPath = socketPath + ".stale"

        // Move the bound socket inode aside before Dispose() so .NET's auto-unlink doesn't remove it,
        // then move it back to simulate a genuine dead Unix Domain Socket left by a crashed daemon.
        let stale = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified)
        stale.Bind(UnixDomainSocketEndPoint(socketPath))
        stale.Listen(1)
        File.Move(socketPath, backupPath)
        stale.Close()
        stale.Dispose()
        File.Move(backupPath, socketPath)
        Assert.True(File.Exists(socketPath))

        use cts = new CancellationTokenSource()
        use recovered = new MacSingleInstanceService(dir, 999003u)
        let result =
            (recovered :> ISingleInstanceService).Enforce([| "daemon" |], false, cts.Token, fun _ -> ())

        match result with
        | SingleInstanceResult.FirstInstance _ -> ()
        | other -> Assert.Fail($"Expected stale socket recovery to yield FirstInstance, got {other}")

        cts.Cancel()
        recovered.Dispose()
        Assert.False(File.Exists(socketPath))
    finally
        if Directory.Exists(dir) then
            Directory.Delete(dir, true)

[<Fact>]
let ``Enforce binds successfully via /tmp fallback when runtimeDir is longer than 100 bytes`` () =
    let longDir = Path.Combine("/tmp", "fshot-long-" + String('x', 105))
    let testUid = 999004u
    use cts = new CancellationTokenSource()
    use svc = new MacSingleInstanceService(longDir, testUid)
    try
        Assert.Equal($"/tmp/fshot-{testUid}.sock", svc.SocketPath)
        let result = (svc :> ISingleInstanceService).Enforce([| "daemon" |], false, cts.Token, fun _ -> ())
        match result with
        | SingleInstanceResult.FirstInstance _ -> ()
        | other -> Assert.Fail($"Expected FirstInstance via /tmp fallback, got {other}")

        Assert.True(File.Exists(svc.SocketPath))
        cts.Cancel()
    finally
        svc.Dispose()
        Assert.False(File.Exists(svc.SocketPath))
