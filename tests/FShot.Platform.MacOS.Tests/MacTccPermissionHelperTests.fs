module FShot.Platform.MacOS.Tests.MacTccPermissionHelperTests

open Xunit
open FShot.Platform.MacOS.Environment

[<Fact>]
let ``MacTccPermissionGate returns Granted without calling request when already allowed`` () =
    let mutable requestCalls = 0
    let gate = MacTccPermissionGate((fun () -> true), (fun () -> requestCalls <- requestCalls + 1; true))

    let status = gate.CheckAndRequestOnce()

    Assert.Equal(ScreenCapturePermissionStatus.Granted, status)
    Assert.Equal(0, requestCalls)
    Assert.False(gate.HasRequestedOnce)

[<Fact>]
let ``MacTccPermissionGate calls request at most once when denied`` () =
    let mutable requestCalls = 0
    let gate = MacTccPermissionGate((fun () -> false), (fun () -> requestCalls <- requestCalls + 1; false))

    let first = gate.CheckAndRequestOnce()
    let second = gate.CheckAndRequestOnce()
    let third = gate.CheckAndRequestOnce()

    Assert.Equal(ScreenCapturePermissionStatus.DeniedPromptRequested, first)
    Assert.Equal(ScreenCapturePermissionStatus.DeniedAlreadyRequested, second)
    Assert.Equal(ScreenCapturePermissionStatus.DeniedAlreadyRequested, third)
    Assert.Equal(1, requestCalls)
    Assert.True(gate.HasRequestedOnce)

[<Fact>]
let ``MacTccPermissionGate does not permanently cache true (macOS 15 revocation)`` () =
    let mutable granted = true
    let mutable requestCalls = 0
    let gate = MacTccPermissionGate((fun () -> granted), (fun () -> requestCalls <- requestCalls + 1; false))

    Assert.True(gate.HasPermission())
    Assert.Equal(ScreenCapturePermissionStatus.Granted, gate.CheckAndRequestOnce())

    // Simulate periodic revocation on macOS 15+ (Sequoia)
    granted <- false

    Assert.False(gate.HasPermission())
    Assert.Equal(ScreenCapturePermissionStatus.DeniedPromptRequested, gate.CheckAndRequestOnce())
    Assert.Equal(1, requestCalls)
    Assert.Equal(ScreenCapturePermissionStatus.DeniedAlreadyRequested, gate.CheckAndRequestOnce())
    Assert.Equal(1, requestCalls)

[<Fact>]
let ``MacTccPermissionHelper returns exact System Settings deep links`` () =
    Assert.Equal(
        "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture",
        MacTccPermissionHelper.getScreenRecordingSettingsUrl ()
    )
    Assert.Equal(
        "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility",
        MacTccPermissionHelper.getAccessibilitySettingsUrl ()
    )

[<Fact>]
let ``MacTccPermissionHelper live preflight P/Invokes succeed without throwing`` () =
    // Do NOT call ensureScreenRecordingPermissionOnce() in automated tests to avoid spawning OS dialogs.
    let _screenRecording = MacTccPermissionHelper.hasScreenRecordingPermission ()
    let _accessibility = MacTccPermissionHelper.hasAccessibilityPermission ()
    Assert.False(MacTccPermissionHelper.hasRequestedScreenRecordingOnce ())
