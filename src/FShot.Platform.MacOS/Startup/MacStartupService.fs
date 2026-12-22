namespace FShot.Platform.MacOS.Startup

open System
open System.IO
open System.Security
open System.Text
open System.Xml.Linq
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Startup
open FShot.Platform.MacOS

/// Tiện ích tạo / kiểm tra / xóa LaunchAgent plist fallback trên macOS.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 3.
module MacLaunchAgent =

    [<Literal>]
    let Label = "org.fshot.FShot"

    [<Literal>]
    let PlistFileName = "org.fshot.FShot.plist"

    let defaultLaunchAgentsDir () : string =
        let home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        Path.Combine(home, "Library", "LaunchAgents")

    let plistPath (launchAgentsDir: string) : string =
        Path.Combine(launchAgentsDir, PlistFileName)

    /// Escape ký tự đặc biệt XML; giữ nguyên dấu cách vì `ProgramArguments` truyền từng phần tử argv trực tiếp.
    let escapeXml (value: string) : string =
        match SecurityElement.Escape(value) with
        | null -> ""
        | s -> s

    /// Sinh nội dung XML plist cho `~/Library/LaunchAgents/org.fshot.FShot.plist`.
    let buildPlistXml (executablePath: string) : string =
        let escapedExe = escapeXml executablePath
        let escapedLabel = escapeXml Label
        $"""<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>Label</key>
    <string>{escapedLabel}</string>
    <key>ProgramArguments</key>
    <array>
        <string>{escapedExe}</string>
        <string>daemon</string>
    </array>
    <key>RunAtLoad</key>
    <true/>
    <key>KeepAlive</key>
    <false/>
    <key>LimitLoadToSessionType</key>
    <string>Aqua</string>
</dict>
</plist>
"""

    /// Kiểm tra file plist có tồn tại và không đặt `<key>Disabled</key><true/>`.
    let isPlistEnabled (filePath: string) : bool =
        if not (File.Exists filePath) then
            false
        else
            try
                let doc = XDocument.Load(filePath)
                match doc.Root with
                | null -> true
                | root ->
                    match root.Element(XName.Get "dict") with
                    | null -> true
                    | dict ->
                        let elements = dict.Elements() |> Seq.toArray
                        let mutable disabled = false
                        let mutable i = 0

                        while not disabled && i + 1 < elements.Length do
                            if elements.[i].Name.LocalName = "key"
                               && elements.[i].Value.Trim() = "Disabled"
                               && elements.[i + 1].Name.LocalName = "true" then
                                disabled <- true
                            i <- i + 1

                        not disabled
            with _ ->
                true

/// Triển khai `IStartupService` cho macOS với chiến lược 2 tầng:
/// 1) `SMAppService.mainApp` khi chạy dưới dạng `MacAppBundle` trên macOS 13+.
/// 2) LaunchAgent plist (`~/Library/LaunchAgents/org.fshot.FShot.plist`) khi unpackaged hoặc macOS < 13.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 3.
type MacStartupService
    (
        packageInfo: IPackageInfo,
        macOsVersion: Version,
        launchAgentsDir: string,
        executablePath: string,
        smAppStatus: unit -> int,
        smAppRegister: unit -> int,
        smAppUnregister: unit -> int
    ) =

    let useSmAppService =
        packageInfo.PackagingKind = PackagingKind.MacAppBundle
        && macOsVersion.Major >= 13

    let plistFile = MacLaunchAgent.plistPath launchAgentsDir

    new(packageInfo: IPackageInfo) =
        let exePath =
            match Environment.ProcessPath with
            | null -> ""
            | p -> p

        MacStartupService(
            packageInfo,
            Environment.OSVersion.Version,
            MacLaunchAgent.defaultLaunchAgentsDir (),
            exePath,
            MacNative.smAppStatus,
            MacNative.smAppRegister,
            MacNative.smAppUnregister
        )

    /// Cho biết service hiện đang chọn nhánh `SMAppService` (true) hay `LaunchAgents` fallback (false).
    member _.UsesSmAppService: bool = useSmAppService

    /// Đường dẫn plist fallback `~/Library/LaunchAgents/org.fshot.FShot.plist`.
    member _.LaunchAgentPlistPath: string = plistFile

    interface IStartupService with
        member _.IsEnabledAsync() =
            async {
                if useSmAppService then
                    return smAppStatus () = 1
                else
                    return MacLaunchAgent.isPlistEnabled plistFile
            }

        member _.SetEnabledAsync(enabled: bool) =
            async {
                if useSmAppService then
                    if enabled then
                        match smAppRegister () with
                        | 0 -> return Ok true
                        | 2 -> return Error StartupError.DisabledByUserInSystemSettings
                        | -1 -> return Error(StartupError.Unsupported "SMAppService requires macOS 13.0 or later")
                        | code -> return Error(StartupError.IoError $"SMAppService.register failed (code {code})")
                    else
                        match smAppUnregister () with
                        | 0 -> return Ok false
                        | -1 -> return Error(StartupError.Unsupported "SMAppService requires macOS 13.0 or later")
                        | code -> return Error(StartupError.IoError $"SMAppService.unregister failed (code {code})")
                else
                    try
                        if enabled then
                            if String.IsNullOrWhiteSpace executablePath then
                                return Error(StartupError.IoError "Unable to determine executable path for LaunchAgent")
                            else
                                if not (Directory.Exists launchAgentsDir) then
                                    Directory.CreateDirectory(launchAgentsDir) |> ignore
                                let xml = MacLaunchAgent.buildPlistXml executablePath
                                File.WriteAllText(plistFile, xml, Encoding.UTF8)
                                return Ok true
                        else
                            if File.Exists plistFile then
                                File.Delete plistFile
                            return Ok false
                    with ex ->
                        return Error(StartupError.IoError ex.Message)
            }
