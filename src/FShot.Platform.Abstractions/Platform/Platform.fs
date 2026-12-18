namespace FShot.Platform.Abstractions.Platform

open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Lifecycle
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Startup
open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.FileExplorer

/// Hệ điều hành đang chạy.
type OsKind =
    | Windows
    | Linux
    | MacOS

/// Kiểu display server / đồ họa đang chạy.
type DisplayServerKind =
    | Win32Desktop
    | X11
    | Wayland
    | Quartz
    | Headless

/// Đặc tính khả năng của môi trường đang chạy, để FShot.UI tự điều chỉnh giao diện.
/// Xem tài liệu 01_01_Overview.md, mục 3.
type PlatformCapabilities =
    {
      Os: OsKind
      DisplayServer: DisplayServerKind
      SupportsProgrammaticGlobalHotkeys: bool
      SupportsVirtualDesktopOverlay: bool
      SupportsSystemTray: bool
      RequiresExternalShortcutSetupHint: bool
    }

/// Hợp đồng định vị cửa sổ overlay đa màn hình.
/// Nhận handle nền tảng trừu tượng (nativeint + descriptor từ Window.TryGetPlatformHandle(),
/// không dùng reflection và không phụ thuộc Win32 HWND).
/// Xem tài liệu 01_04_OverlayHostStrategy.md, mục 3.
type IOverlayWindowPositioner =
    /// Áp vị trí/kích thước cửa sổ theo physical pixel (Win32 SetWindowPos) hoặc no-op
    /// (Wayland ủy quyền cho WindowState.FullScreen).
    abstract ApplyVirtualBounds:
        handle: nativeint *
        handleDescriptor: string *
        logicalBounds: Rect *
        physicalBounds: Rect ->
            unit

/// Bản ghi bất biến gom toàn bộ dịch vụ nền tảng, là điểm tiêm phụ thuộc duy nhất cho FShot.UI.
/// Khởi tạo một lần tại Composition Root (Program.fs).
/// Xem tài liệu 01_01_Overview.md, mục 3.
type PlatformServices =
    {
      Capabilities: PlatformCapabilities
      Paths: IPlatformPaths
      PackageInfo: IPackageInfo
      Screens: IScreenEnumerator
      Capture: ICaptureService
      Clipboard: IClipboardService
      Hotkeys: IGlobalHotkeyService
      SingleInstance: ISingleInstanceService
      Startup: IStartupService
      FileExplorer: IFileExplorerService
      Notifications: INotificationService
      OverlayPositioner: IOverlayWindowPositioner
    }
