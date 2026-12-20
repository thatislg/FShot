module FShot.Platform.Linux.Tests.WaylandPortalHotkeyServiceTests

open FShot.Core.Domain
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Linux.Dbus
open FShot.Platform.Linux.Wayland
open Xunit

[<Fact>]
let ``shortcutIdOfAction ánh xạ đủ 3 hành động`` () =
    Assert.Equal("capture-gui", WaylandPortalHotkeyProtocol.shortcutIdOfAction HotkeyAction.CaptureGui)
    Assert.Equal("capture-fullscreen", WaylandPortalHotkeyProtocol.shortcutIdOfAction HotkeyAction.CaptureFullScreen)
    Assert.Equal("capture-cursor-screen", WaylandPortalHotkeyProtocol.shortcutIdOfAction HotkeyAction.CaptureScreenAtCursor)

[<Fact>]
let ``shortcutIdToAction ánh xạ ngược đúng và trả None cho id lạ`` () =
    Assert.Equal(Some HotkeyAction.CaptureGui, WaylandPortalHotkeyProtocol.shortcutIdToAction "capture-gui")
    Assert.Equal(Some HotkeyAction.CaptureFullScreen, WaylandPortalHotkeyProtocol.shortcutIdToAction "capture-fullscreen")
    Assert.Equal(Some HotkeyAction.CaptureScreenAtCursor, WaylandPortalHotkeyProtocol.shortcutIdToAction "capture-cursor-screen")
    Assert.Equal(None, WaylandPortalHotkeyProtocol.shortcutIdToAction "unknown-id")

[<Fact>]
let ``shortcutId và shortcutIdToAction khớp nhau cho mọi hành động`` () =
    for action in [ HotkeyAction.CaptureGui; HotkeyAction.CaptureFullScreen; HotkeyAction.CaptureScreenAtCursor ] do
        let id = WaylandPortalHotkeyProtocol.shortcutIdOfAction action
        Assert.Equal(Some action, WaylandPortalHotkeyProtocol.shortcutIdToAction id)

[<Fact>]
let ``preferredTriggerOf format phím trên Linux (nhãn Super)`` () =
    let binding =
        { Action = HotkeyAction.CaptureGui
          Parsed = { Modifiers = KeyModifiers.Meta; Key = LogicalHotkeyKey.PrintScreen } }
    Assert.Equal("Super+PrintScreen", WaylandPortalHotkeyProtocol.preferredTriggerOf binding)

[<Fact>]
let ``buildShortcutDescriptors tạo đúng id, mô tả và trigger`` () =
    let bindings =
        [
          { Action = HotkeyAction.CaptureGui; Parsed = { Modifiers = KeyModifiers.None; Key = LogicalHotkeyKey.PrintScreen } }
          { Action = HotkeyAction.CaptureFullScreen; Parsed = { Modifiers = KeyModifiers.Shift; Key = LogicalHotkeyKey.Function 11 } }
        ]
    let descriptors = WaylandPortalHotkeyProtocol.buildShortcutDescriptors bindings

    Assert.Equal(2, List.length descriptors)

    let gui = descriptors |> List.find (fun (id, _, _, _) -> id = "capture-gui")
    Assert.Equal(HotkeyAction.CaptureGui, let _, a, _, _ = gui in a)
    Assert.Equal("Capture screenshot (GUI)", let _, _, d, _ = gui in d)
    Assert.Equal("PrintScreen", let _, _, _, t = gui in t)

    let full = descriptors |> List.find (fun (id, _, _, _) -> id = "capture-fullscreen")
    Assert.Equal("Shift+F11", let _, _, _, t = full in t)
