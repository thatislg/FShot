namespace FShot.UI

open FShot.Core.Domain
open FShot.Platform.Common.Config
open FShot.UI.Localization

/// Cầu nối cho các cửa sổ biên dịch trước `App` (như SettingsWindow) có thể yêu cầu
/// App áp dụng lại cấu hình runtime mà không tạo tham chiếu tới (forward reference).
module ConfigRuntime =

    /// Callback do App đăng ký lúc khởi động để áp dụng cấu hình cho instance đang chạy.
    let mutable applyCallback: (unit -> Result<unit, string>) option = None

    /// Yêu cầu App áp dụng cấu hình mới (refresh snapshot + rebind hotkey + sync startup).
    let apply() : Result<unit, string> =
        match applyCallback with
        | Some f -> f()
        | None -> Error (Localizer.get "config.error.appNotReady")

    /// Câu hiển thị cho lỗi cấu hình theo ngôn ngữ hiện hành (11_13, mục 3.4).
    let describeConfigError (error: ConfigError) : string =
        match error with
        | WriteFailed detail -> Localizer.format "config.error.writeFailed" [ box detail ]
        | SourceNotFound path -> Localizer.format "config.error.sourceNotFound" [ box path ]
        | InvalidJson path -> Localizer.format "config.error.invalidJson" [ box path ]
        | ProcessFailed detail -> Localizer.format "config.error.processFailed" [ box detail ]
        | ResetFailed detail -> Localizer.format "config.error.resetFailed" [ box detail ]
