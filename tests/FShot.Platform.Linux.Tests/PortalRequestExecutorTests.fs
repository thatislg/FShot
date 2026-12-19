module FShot.Platform.Linux.Tests.PortalRequestExecutorTests

open FShot.Core.Domain
open FShot.Platform.Linux.Dbus
open Xunit

[<Fact>]
let ``normalizeSender bỏ dấu ':' và đổi '.' thành '_'`` () =
    Assert.Equal("1_142", PortalProtocol.normalizeSender ":1.142")
    Assert.Equal("1_0", PortalProtocol.normalizeSender ":1.0")
    Assert.Equal("1_42", PortalProtocol.normalizeSender "1.42")

[<Fact>]
let ``mapResponseCode ánh xạ 0u → Ok`` () =
    match PortalProtocol.mapResponseCode 0u with
    | Ok () -> ()
    | Error _ -> Assert.Fail("Expected Ok")

[<Fact>]
let ``mapResponseCode ánh xạ 1u → UserCancelled`` () =
    match PortalProtocol.mapResponseCode 1u with
    | Error CaptureError.UserCancelled -> ()
    | _ -> Assert.Fail("Expected UserCancelled")

[<Fact>]
let ``mapResponseCode ánh xạ 2u → CaptureApiNotAvailable`` () =
    match PortalProtocol.mapResponseCode 2u with
    | Error CaptureError.CaptureApiNotAvailable -> ()
    | _ -> Assert.Fail("Expected CaptureApiNotAvailable")

[<Fact>]
let ``mapResponseCode ánh xạ mã lạ → Unknown`` () =
    match PortalProtocol.mapResponseCode 99u with
    | Error (CaptureError.Unknown _) -> ()
    | _ -> Assert.Fail("Expected Unknown")
