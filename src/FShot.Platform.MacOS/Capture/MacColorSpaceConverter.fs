namespace FShot.Platform.MacOS.Capture

open FShot.Platform.MacOS

/// Không gian màu nguồn của buffer ảnh macOS đầu vào.
type MacColorSpace =
    | SRgb
    | DisplayP3

/// Kết quả chuẩn hóa pixel BGRA8888 sang không gian màu `sRGB`.
type NormalizedBgraImage =
    {
      Pixels: byte[]
      Width: int
      Height: int
      Stride: int
    }

/// Bộ chuẩn hóa pixel & không gian màu (`Display P3` → `sRGB`, `BGRA8888`).
/// Xem tài liệu 02_02_ScreenCaptureAndColorSpace.md, mục 3.
module MacColorSpaceConverter =

    let private toNativeColorSpace =
        function
        | SRgb -> 0
        | DisplayP3 -> 1

    /// Chuyển buffer `BGRA8888` từ `srcColorSpace` sang buffer `sRGB` `BGRA8888`
    /// (`premultipliedFirst | byteOrder32Little`) chặt (stride = width * 4).
    let convertToSrgbBgra
        (srcBgra: byte[])
        (width: int)
        (height: int)
        (srcStride: int)
        (srcColorSpace: MacColorSpace)
        : Result<NormalizedBgraImage, string> =
        if isNull srcBgra then
            Error "Source buffer is null."
        elif width <= 0 || height <= 0 then
            Error(sprintf "Invalid image dimensions: %dx%d." width height)
        elif srcStride < width * 4 then
            Error(sprintf "Invalid source stride: %d (expected >= %d)." srcStride (width * 4))
        elif int64 srcBgra.Length < int64 srcStride * int64 height then
            Error "Source buffer is smaller than stride * height."
        else
            let outStrideExpected = width * 4
            let totalBytes = int64 outStrideExpected * int64 height
            if totalBytes <= 0L || totalBytes > int64 System.Int32.MaxValue then
                Error "Image size exceeds managed buffer limit."
            else
                let outBuffer = Array.zeroCreate<byte> (int totalBytes)
                match
                    MacNative.convertBgraToSrgb
                        srcBgra
                        width
                        height
                        srcStride
                        (toNativeColorSpace srcColorSpace)
                        outBuffer
                with
                | Some actualStride ->
                    Ok
                        {
                          Pixels = outBuffer
                          Width = width
                          Height = height
                          Stride = actualStride
                        }
                | None ->
                    Error "CoreGraphics failed to convert buffer to sRGB BGRA8888."
