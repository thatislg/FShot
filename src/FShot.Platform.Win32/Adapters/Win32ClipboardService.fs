namespace FShot.Platform.Win32

open System
open System.Runtime.InteropServices
open FShot.Core.Domain
open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.Win32.Clipboard

/// Triển khai IClipboardService cho Windows (Win32 Clipboard: CF_DIB + PNG).
type Win32ClipboardService() =
    interface IClipboardService with
        member _.SetImagePngAsync(pngBytes, rawResultOpt) =
            async {
                let width, height, bgra =
                    match rawResultOpt with
                    | Some r -> r.Width, r.Height, r.Pixels
                    | None ->
                        // Không có raw pixel -> giải mã PNG để lấy BGRA cho CF_DIB.
                        use bitmap = SkiaSharp.SKBitmap.Decode(pngBytes)
                        if isNull bitmap then
                            0, 0, Array.empty<byte>
                        else
                            let px = Array.zeroCreate<byte> (bitmap.Width * bitmap.Height * 4)
                            let ptr = bitmap.GetPixels()
                            if ptr <> IntPtr.Zero then
                                Marshal.Copy(ptr, px, 0, px.Length)
                            bitmap.Width, bitmap.Height, px

                let ok = ClipboardService.copyImageToClipboard width height pngBytes bgra
                if ok then return Ok ()
                else return Error(ClipboardError.OperationFailed "Failed to copy image to clipboard")
            }

        member _.SetTextAsync(text) =
            async {
                if ClipboardService.copyTextToClipboard text then return Ok ()
                else return Error(ClipboardError.OperationFailed "Failed to copy text to clipboard")
            }
