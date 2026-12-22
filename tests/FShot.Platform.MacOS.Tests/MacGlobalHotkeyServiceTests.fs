namespace FShot.Platform.MacOS.Tests

open Xunit
open FShot.Core.Domain
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.MacOS.Hotkeys

module MacGlobalHotkeyServiceTests =

    [<Fact>]
    let ``toCarbonModifiers maps Meta Shift Alt Ctrl accurately`` () =
        Assert.Equal(MacHotkeyMapping.CmdKey, MacHotkeyMapping.toCarbonModifiers KeyModifiers.Meta)
        Assert.Equal(MacHotkeyMapping.ShiftKey, MacHotkeyMapping.toCarbonModifiers KeyModifiers.Shift)
        Assert.Equal(MacHotkeyMapping.OptionKey, MacHotkeyMapping.toCarbonModifiers KeyModifiers.Alt)
        Assert.Equal(MacHotkeyMapping.ControlKey, MacHotkeyMapping.toCarbonModifiers KeyModifiers.Ctrl)
        Assert.Equal(
            MacHotkeyMapping.CmdKey ||| MacHotkeyMapping.ShiftKey,
            MacHotkeyMapping.toCarbonModifiers (KeyModifiers.Meta ||| KeyModifiers.Shift)
        )

    [<Fact>]
    let ``tryToCarbonKeyCode maps non-contiguous ANSI letters digits and function keys`` () =
        Assert.Equal(Ok 0x00u, MacHotkeyMapping.tryToCarbonKeyCode (Letter 'A'))
        Assert.Equal(Ok 0x07u, MacHotkeyMapping.tryToCarbonKeyCode (Letter 'X'))
        Assert.Equal(Ok 0x01u, MacHotkeyMapping.tryToCarbonKeyCode (Letter 's'))
        Assert.Equal(Ok 0x1Du, MacHotkeyMapping.tryToCarbonKeyCode (Digit 0))
        Assert.Equal(Ok 0x12u, MacHotkeyMapping.tryToCarbonKeyCode (Digit 1))
        Assert.Equal(Ok 0x7Au, MacHotkeyMapping.tryToCarbonKeyCode (Function 1))
        Assert.Equal(Ok 0x69u, MacHotkeyMapping.tryToCarbonKeyCode (Function 13))
        Assert.True(Result.isError (MacHotkeyMapping.tryToCarbonKeyCode PrintScreen))

    [<Fact>]
    let ``Start reports PartiallyRegistered for PrintScreen while registering valid bindings`` () =
        let mutable registerCount = 0
        let mutable fired: HotkeyAction option = None
        let mutable nativeCb: (uint32 -> unit) option = None

        use service =
            new MacGlobalHotkeyService(
                install = (fun cb -> nativeCb <- Some cb; true),
                register = (fun id _ _ ->
                    registerCount <- registerCount + 1
                    (0, nativeint id)),
                unregister = (fun _ -> ()),
                uninstall = (fun () -> ()),
                hasGuiSession = (fun () -> true)
            )

        let bindings =
            [
              { Action = HotkeyAction.CaptureGui; Parsed = { Modifiers = KeyModifiers.Meta ||| KeyModifiers.Shift; Key = Letter 'X' } }
              { Action = HotkeyAction.CaptureFullScreen; Parsed = { Modifiers = KeyModifiers.None; Key = PrintScreen } }
            ]

        let status = (service :> IGlobalHotkeyService).Start(bindings, fun a -> fired <- Some a)
        Assert.Equal(1, registerCount)

        match status with
        | HotkeyRegistrationStatus.PartiallyRegistered failed ->
            Assert.Single(failed) |> ignore
            let action, keyName, _ = failed.Head
            Assert.Equal(HotkeyAction.CaptureFullScreen, action)
            Assert.Equal("PrintScreen", keyName)
        | other -> Assert.Fail(sprintf "Expected PartiallyRegistered, got %A" other)

        nativeCb.Value 1u
        Assert.Equal(Some HotkeyAction.CaptureGui, fired)

    [<Fact>]
    let ``UpdateBindings skips unregister and re-register when bindings are unchanged`` () =
        let mutable registerCount = 0
        let mutable unregisterCount = 0

        use service =
            new MacGlobalHotkeyService(
                install = (fun _ -> true),
                register = (fun id _ _ ->
                    registerCount <- registerCount + 1
                    (0, nativeint id)),
                unregister = (fun _ -> unregisterCount <- unregisterCount + 1),
                uninstall = (fun () -> ()),
                hasGuiSession = (fun () -> true)
            )

        let bindings =
            [ { Action = HotkeyAction.CaptureGui; Parsed = { Modifiers = KeyModifiers.Meta ||| KeyModifiers.Shift; Key = Letter 'X' } } ]

        let svc = service :> IGlobalHotkeyService
        Assert.Equal(HotkeyRegistrationStatus.Registered, svc.Start(bindings, ignore))
        Assert.Equal(1, registerCount)
        Assert.Equal(0, unregisterCount)

        // Gọi lại với cùng danh sách -> skip hoàn toàn
        Assert.Equal(HotkeyRegistrationStatus.Registered, svc.UpdateBindings(bindings))
        Assert.Equal(1, registerCount)
        Assert.Equal(0, unregisterCount)

        // Đổi binding -> unregister cái cũ và register cái mới
        let updated =
            [ { Action = HotkeyAction.CaptureGui; Parsed = { Modifiers = KeyModifiers.Ctrl ||| KeyModifiers.Alt; Key = Letter 'S' } } ]

        Assert.Equal(HotkeyRegistrationStatus.Registered, svc.UpdateBindings(updated))
        Assert.Equal(2, registerCount)
        Assert.Equal(1, unregisterCount)

        svc.Stop()
        Assert.Equal(2, unregisterCount)
