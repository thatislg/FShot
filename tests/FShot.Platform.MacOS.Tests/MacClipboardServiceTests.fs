module FShot.Platform.MacOS.Tests.MacClipboardServiceTests

open System
open Xunit
open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.MacOS.Clipboard

/// 1x1 transparent PNG byte payload.
let private minimalPng =
    Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="
    )

[<Fact>]
let ``MacClipboardService validates empty PNG and null text payloads`` () =
    let svc = MacClipboardService((fun _ -> failwith "Should not call native"), (fun _ -> failwith "Should not call native")) :> IClipboardService

    match svc.SetImagePngAsync([||], None) |> Async.RunSynchronously with
    | Error (ClipboardError.OperationFailed _) -> ()
    | other -> Assert.Fail($"Expected OperationFailed for empty PNG, got {other}")

    match svc.SetTextAsync(null) |> Async.RunSynchronously with
    | Error (ClipboardError.OperationFailed _) -> ()
    | other -> Assert.Fail($"Expected OperationFailed for null text, got {other}")

[<Fact>]
let ``MacClipboardService delegates PNG and text and maps failure to ClipboardUnavailable`` () =
    let mutable lastPngLen = 0
    let mutable lastText = ""
    let svc =
        MacClipboardService(
            (fun bytes -> lastPngLen <- bytes.Length; true),
            (fun txt -> lastText <- txt; true)
        ) :> IClipboardService

    Assert.Equal(Ok(), svc.SetImagePngAsync(minimalPng, None) |> Async.RunSynchronously)
    Assert.Equal(minimalPng.Length, lastPngLen)

    Assert.Equal(Ok(), svc.SetTextAsync("Xin chào 日本語") |> Async.RunSynchronously)
    Assert.Equal("Xin chào 日本語", lastText)

    let failing = MacClipboardService((fun _ -> false), (fun _ -> false)) :> IClipboardService
    match failing.SetImagePngAsync(minimalPng, None) |> Async.RunSynchronously with
    | Error (ClipboardError.ClipboardUnavailable _) -> ()
    | other -> Assert.Fail($"Expected ClipboardUnavailable, got {other}")

    match failing.SetTextAsync("test") |> Async.RunSynchronously with
    | Error (ClipboardError.ClipboardUnavailable _) -> ()
    | other -> Assert.Fail($"Expected ClipboardUnavailable, got {other}")

[<Fact>]
let ``MacClipboardService writes UTF-8 text and PNG to live NSPasteboard`` () =
    let svc = MacClipboardService() :> IClipboardService

    let pngRes = svc.SetImagePngAsync(minimalPng, None) |> Async.RunSynchronously
    Assert.Equal(Ok(), pngRes)

    let textRes = svc.SetTextAsync("FShot NSPasteboard UTF-8 Tiếng Việt 日本語") |> Async.RunSynchronously
    Assert.Equal(Ok(), textRes)
