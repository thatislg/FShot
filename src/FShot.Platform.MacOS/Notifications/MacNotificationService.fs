namespace FShot.Platform.MacOS.Notifications

open FShot.Platform.Abstractions.FileExplorer
open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.Paths
open FShot.Platform.MacOS

/// Triển khai `INotificationService` trên macOS:
/// - Chỉ khởi tạo `UNUserNotificationCenter` khi `PackagingKind = MacAppBundle`
///   (tránh Objective-C exception trên raw executable khi dev/CLI).
/// - Khi click thông báo native có `SavedFilePath`, gọi `IFileExplorerService.RevealFile`.
/// - Khi unpackaged hoặc native trả `false` (thiếu quyền), tự động fallback sang `fallback` (`AvaloniaNotificationService`).
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 6.
type MacNotificationService
    (
        packageInfo: IPackageInfo,
        fallback: INotificationService,
        fileExplorer: IFileExplorerService,
        tryInitNative: (string -> unit) -> bool,
        tryShowNative: string -> string -> string option -> bool
    ) =

    let nativeEnabled =
        if packageInfo.PackagingKind = PackagingKind.MacAppBundle then
            try
                tryInitNative (fun savedPath -> fileExplorer.RevealFile(savedPath) |> ignore)
            with _ ->
                false
        else
            false

    new(packageInfo: IPackageInfo, fallback: INotificationService, fileExplorer: IFileExplorerService) =
        MacNotificationService(
            packageInfo,
            fallback,
            fileExplorer,
            MacNative.notificationInit,
            MacNative.notificationShow
        )

    /// Cho biết service có đang dùng backend native `UNUserNotificationCenter` hay đang fallback sang Avalonia UI.
    member _.IsNativeEnabled: bool = nativeEnabled

    interface INotificationService with
        member _.Show(payload: NotificationPayload) : unit =
            if nativeEnabled then
                let shown =
                    try
                        tryShowNative payload.Title payload.Body payload.SavedFilePath
                    with _ ->
                        false

                if not shown then
                    fallback.Show(payload)
            else
                fallback.Show(payload)
