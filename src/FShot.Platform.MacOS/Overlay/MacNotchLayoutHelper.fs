namespace FShot.Platform.MacOS.Overlay

open System
open FShot.Core.Geometry
open FShot.Platform.MacOS.Screen

/// Hỗ trợ né vùng khuyết camera (notch) trên MacBook đời mới (`safeAreaInsets.top`).
/// Nền ảnh chụp (freeze-frame) vẫn phủ kín toàn bộ `VirtualBounds`; helper này chỉ dùng
/// để clamp tọa độ UI nổi (toolbar, thanh gợi ý / hint text) xuống dưới notch.
/// Xem tài liệu 02_03_OverlaySpacesAndNotch.md, mục 3–4.
module MacNotchLayoutHelper =

    /// Trả về độ cao vùng notch an toàn (luôn >= 0.0).
    let getSafeAreaTop (detail: MacDisplayDetail) : float =
        Math.Max(0.0, detail.SafeAreaInsetTop)

    /// Trả về vùng an toàn cho UI nổi trên màn hình (đã trừ `safeAreaInsets.top` ở cạnh trên).
    let getSafeOverlayContentBounds (detail: MacDisplayDetail) : Rect =
        let inset = Math.Min(getSafeAreaTop detail, detail.Info.VirtualBounds.Height)
        {
          X = detail.Info.VirtualBounds.X
          Y = detail.Info.VirtualBounds.Y + inset
          Width = detail.Info.VirtualBounds.Width
          Height = Math.Max(0.0, detail.Info.VirtualBounds.Height - inset)
        }

    /// Đảm bảo tọa độ Y của UI nổi (toolbar / hint) không bị notch che ở cạnh trên màn hình.
    let clampFloatingUiTop (screenTop: float) (safeAreaInsetTop: float) (uiY: float) : float =
        let minTop = screenTop + Math.Max(0.0, safeAreaInsetTop)
        Math.Max(minTop, uiY)

    /// Clamp toàn bộ khung chữ nhật của UI nổi nằm gọn trong vùng nhìn thấy được (tránh notch và mép màn hình).
    let clampFloatingUiRect (screenBounds: Rect) (safeAreaInsetTop: float) (uiRect: Rect) : Rect =
        let safeTop = screenBounds.Top + Math.Max(0.0, safeAreaInsetTop)
        let maxX = Math.Max(screenBounds.Left, screenBounds.Right - uiRect.Width)
        let maxY = Math.Max(safeTop, screenBounds.Bottom - uiRect.Height)
        let clampedX = Math.Max(screenBounds.Left, Math.Min(uiRect.X, maxX))
        let clampedY = Math.Max(safeTop, Math.Min(uiRect.Y, maxY))
        {
          X = clampedX
          Y = clampedY
          Width = uiRect.Width
          Height = uiRect.Height
        }

    /// Đọc trực tiếp chiều cao notch (`safeAreaInsets.top`) cho một `screenIndex` từ WindowServer.
    let getNotchHeightForScreen (screens: MacScreenEnumerator) (screenIndex: int) : float =
        match screens.GetDisplayDetails() |> List.tryFind (fun d -> d.Info.Index = screenIndex) with
        | Some d -> getSafeAreaTop d
        | None -> 0.0
