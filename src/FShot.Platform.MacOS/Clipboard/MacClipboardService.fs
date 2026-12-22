namespace FShot.Platform.MacOS.Clipboard

open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.MacOS

/// Triển khai `IClipboardService` trên macOS qua `NSPasteboard.generalPasteboard` (`libfshot_macos.dylib`).
/// Dữ liệu được daemon `pboard` của hệ điều hành lưu giữ bền vững ngay cả khi CLI one-shot thoát.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 4.
type MacClipboardService(setPng: byte[] -> bool, setText: string -> bool) =

    new() = MacClipboardService(MacNative.clipboardSetPng, MacNative.clipboardSetText)

    interface IClipboardService with
        member _.SetImagePngAsync(pngBytes, _rawResultOpt) =
            async {
                if isNull pngBytes || pngBytes.Length = 0 then
                    return Error(ClipboardError.OperationFailed "PNG payload is empty")
                else
                    try
                        if setPng pngBytes then
                            return Ok()
                        else
                            return Error(ClipboardError.ClipboardUnavailable "NSPasteboard rejected PNG data")
                    with ex ->
                        return Error(ClipboardError.OperationFailed ex.Message)
            }

        member _.SetTextAsync(text) =
            async {
                if isNull text then
                    return Error(ClipboardError.OperationFailed "Text payload is null")
                else
                    try
                        if setText text then
                            return Ok()
                        else
                            return Error(ClipboardError.ClipboardUnavailable "NSPasteboard rejected text data")
                    with ex ->
                        return Error(ClipboardError.OperationFailed ex.Message)
            }
