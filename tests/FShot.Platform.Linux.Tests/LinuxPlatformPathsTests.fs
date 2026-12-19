module FShot.Platform.Linux.Tests.LinuxPlatformPathsTests

open System
open System.IO
open FShot.Platform.Linux.Paths
open Xunit

let private withEnv (mutations: (string * string option) list) (action: unit -> 'T) : 'T =
    let saved = mutations |> List.map (fun (k, _) -> k, Environment.GetEnvironmentVariable(k))
    try
        for (k, v) in mutations do
            match v with
            | Some value -> Environment.SetEnvironmentVariable(k, value)
            | None -> Environment.SetEnvironmentVariable(k, null)
        action ()
    finally
        for (k, v) in saved do
            Environment.SetEnvironmentVariable(k, v)

// ---------- xdgOrDefault ----------

[<Fact>]
let ``xdgOrDefault chấp nhận đường dẫn tuyệt đối`` () =
    withEnv [ "XDG_CONFIG_HOME", Some "/custom/config" ] (fun () ->
        Assert.Equal("/custom/config", LinuxPathResolution.xdgOrDefault "XDG_CONFIG_HOME" "/fallback"))

[<Fact>]
let ``xdgOrDefault từ chối đường dẫn tương đối`` () =
    withEnv [ "XDG_CONFIG_HOME", Some "relative/path" ] (fun () ->
        Assert.Equal("/fallback", LinuxPathResolution.xdgOrDefault "XDG_CONFIG_HOME" "/fallback"))

[<Fact>]
let ``xdgOrDefault từ chối chuỗi rỗng`` () =
    withEnv [ "XDG_CONFIG_HOME", Some "" ] (fun () ->
        Assert.Equal("/fallback", LinuxPathResolution.xdgOrDefault "XDG_CONFIG_HOME" "/fallback"))

// ---------- user-dirs.dirs ----------

[<Fact>]
let ``parsePicturesDirFromUserDirs thay $HOME và giữ Unicode`` () =
    let tmp = Path.Combine(Path.GetTempPath(), "FShot_test_" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory(tmp) |> ignore
    try
        let userDirs = Path.Combine(tmp, "user-dirs.dirs")
        File.WriteAllText(userDirs, "XDG_PICTURES_DIR=\"$HOME/Hình ảnh\"\nXDG_DOWNLOAD_DIR=\"$HOME/Downloads\"\n")
        match LinuxPathResolution.parsePicturesDirFromUserDirs tmp "/home/testuser" with
        | Some dir -> Assert.Equal("/home/testuser/Hình ảnh", dir)
        | None -> Assert.Fail("Expected parsed pictures dir")
    finally
        if Directory.Exists tmp then Directory.Delete(tmp, true)

[<Fact>]
let ``parsePicturesDirFromUserDirs trả None khi file không tồn tại`` () =
    let tmp = Path.Combine(Path.GetTempPath(), "FShot_test_" + Guid.NewGuid().ToString("N"))
    Assert.Equal(None, LinuxPathResolution.parsePicturesDirFromUserDirs tmp "/home/testuser")

// ---------- defaultPicturesDir ----------

[<Fact>]
let ``defaultPicturesDir dùng XDG_PICTURES_DIR khi tuyệt đối`` () =
    withEnv [ "XDG_PICTURES_DIR", Some "/custom/pics" ] (fun () ->
        Assert.Equal("/custom/pics", LinuxPathResolution.defaultPicturesDir()))

// ---------- flameshotIniCandidates ----------

[<Fact>]
let ``flameshotIniCandidates gồm native flatpak snap`` () =
    let candidates = LinuxPathResolution.flameshotIniCandidates()
    Assert.Equal(3, candidates.Length)
    Assert.Contains(candidates, fun c -> c.EndsWith(".config/flameshot/flameshot.ini", StringComparison.Ordinal))
    Assert.Contains(candidates, fun c -> c.Contains(".var/app/org.flameshot.Flameshot/config/flameshot/flameshot.ini"))
    Assert.Contains(candidates, fun c -> c.Contains("snap/flameshot/current/.config/flameshot/flameshot.ini"))

// ---------- runtimeDir ----------

[<Fact>]
let ``runtimeDirFallback chứa fshot-uid và tồn tại`` () =
    let dir = LinuxPathResolution.runtimeDirFallback()
    Assert.True(Directory.Exists dir)
    Assert.Contains("fshot-", dir)

[<Fact>]
let ``runtimeDir dùng XDG_RUNTIME_DIR khi tuyệt đối`` () =
    withEnv [ "XDG_RUNTIME_DIR", Some "/run/user/1000" ] (fun () ->
        Assert.Equal(Path.Combine("/run/user/1000", "fshot"), LinuxPathResolution.runtimeDir()))
