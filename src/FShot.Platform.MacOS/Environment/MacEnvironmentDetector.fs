namespace FShot.Platform.MacOS.Environment

open System
open System.Runtime.InteropServices
open FShot.Platform.Abstractions.Platform
open FShot.Platform.MacOS

/// Bản chụp bất biến môi trường macOS tại thời điểm khởi tạo Composition Root.
/// Xem tài liệu 01_02_TccPermissionsAndEnvironment.md, mục 1.
type MacEnvironmentInfo =
    {
      MacOsVersion: Version
      Architecture: Architecture
      IsAppBundle: bool
      IsSandboxed: bool
      HasSeparateSpaces: bool
      DisplayServer: DisplayServerKind
    }

/// Bộ nhận diện môi trường macOS và ánh xạ sang `PlatformCapabilities`.
/// Xem tài liệu 01_02_TccPermissionsAndEnvironment.md, mục 1.
module MacEnvironmentDetector =

    /// Kiểm tra đường dẫn thực thi có nằm trong cấu trúc `<Name>.app/Contents/MacOS/<binary>` hay không.
    let isAppBundlePath (processPath: string) : bool =
        if String.IsNullOrWhiteSpace processPath then
            false
        else
            let segments =
                processPath.Split([| '/'; '\\' |], StringSplitOptions.RemoveEmptyEntries)

            let mutable found = false
            let mutable i = 0

            while not found && i + 3 < segments.Length do
                let seg0 = segments.[i]
                let seg1 = segments.[i + 1]
                let seg2 = segments.[i + 2]

                if seg0.Length > 4
                   && seg0.EndsWith(".app", StringComparison.OrdinalIgnoreCase)
                   && seg1.Equals("Contents", StringComparison.OrdinalIgnoreCase)
                   && seg2.Equals("MacOS", StringComparison.OrdinalIgnoreCase) then
                    found <- true

                i <- i + 1

            found

    /// Kiểm tra tiến trình có đang chạy trong App Sandbox dựa trên biến môi trường `APP_SANDBOX_CONTAINER_ID`.
    let isSandboxedFromEnv (sandboxContainerId: string) : bool =
        not (String.IsNullOrWhiteSpace sandboxContainerId)

    /// Ánh xạ giá trị `com.apple.spaces` / `spans-displays` sang `HasSeparateSpaces`.
    /// Mặc định trên macOS (`None` hoặc `Some false`) là `true` ("Displays have separate Spaces").
    let resolveHasSeparateSpaces (spansDisplays: bool option) : bool =
        match spansDisplays with
        | Some true -> false
        | Some false
        | None -> true

    /// Xác định display server từ trạng thái GUI WindowServer session.
    let resolveDisplayServer (hasGuiSession: bool) : DisplayServerKind =
        if hasGuiSession then
            DisplayServerKind.Quartz
        else
            DisplayServerKind.Headless

    /// Ánh xạ `MacEnvironmentInfo` sang `PlatformCapabilities` (giữ nguyên hợp đồng Abstractions).
    let toPlatformCapabilities (info: MacEnvironmentInfo) : PlatformCapabilities =
        {
          Os = OsKind.MacOS
          DisplayServer = info.DisplayServer
          SupportsProgrammaticGlobalHotkeys = true
          SupportsVirtualDesktopOverlay = not info.HasSeparateSpaces
          SupportsSystemTray = true
          RequiresExternalShortcutSetupHint = false
        }

    /// Thu thập `MacEnvironmentInfo` từ các nguồn phụ thuộc có thể tiêm vào (hữu ích cho unit test).
    let detectWith
        (macOsVersion: Version)
        (architecture: Architecture)
        (processPath: string)
        (sandboxContainerId: string)
        (hasSeparateSpaces: bool)
        (hasGuiSession: bool)
        : MacEnvironmentInfo =
        {
          MacOsVersion = macOsVersion
          Architecture = architecture
          IsAppBundle = isAppBundlePath processPath
          IsSandboxed = isSandboxedFromEnv sandboxContainerId
          HasSeparateSpaces = hasSeparateSpaces
          DisplayServer = resolveDisplayServer hasGuiSession
        }

    /// Thu thập bản chụp môi trường macOS thực tế từ hệ thống hiện hành.
    let detect () : MacEnvironmentInfo =
        let processPath =
            match Environment.ProcessPath with
            | null -> ""
            | p -> p

        let sandboxContainerId =
            match Environment.GetEnvironmentVariable("APP_SANDBOX_CONTAINER_ID") with
            | null -> ""
            | v -> v

        detectWith
            Environment.OSVersion.Version
            RuntimeInformation.OSArchitecture
            processPath
            sandboxContainerId
            (MacNative.hasSeparateSpaces ())
            (MacNative.hasGuiSession ())

    /// Thu thập `PlatformCapabilities` thực tế cho macOS.
    let detectCapabilities () : PlatformCapabilities =
        detect () |> toPlatformCapabilities
