module FShot.UI.Tests.HotkeyParserTests

open FShot.Platform.Common.Hotkeys
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Platform
open Xunit

[<Fact>]
let ``parse bare PrintScreen`` () =
    match HotkeyParser.parse "PrintScreen" with
    | Ok parsed ->
        Assert.Equal(KeyModifiers.None, parsed.Modifiers)
        Assert.Equal(LogicalHotkeyKey.PrintScreen, parsed.Key)
    | Error err -> Assert.True(false, sprintf "Unexpected error: %s" err)

[<Fact>]
let ``parse Win+Shift+X`` () =
    match HotkeyParser.parse "Win+Shift+X" with
    | Ok parsed ->
        Assert.Equal(KeyModifiers.Meta ||| KeyModifiers.Shift, parsed.Modifiers)
        Assert.Equal(LogicalHotkeyKey.Letter 'X', parsed.Key)
    | Error err -> Assert.True(false, sprintf "Unexpected error: %s" err)

[<Fact>]
let ``parse Ctrl+Alt+S`` () =
    match HotkeyParser.parse "Ctrl+Alt+S" with
    | Ok parsed ->
        Assert.Equal(KeyModifiers.Ctrl ||| KeyModifiers.Alt, parsed.Modifiers)
        Assert.Equal(LogicalHotkeyKey.Letter 'S', parsed.Key)
    | Error err -> Assert.True(false, sprintf "Unexpected error: %s" err)

[<Fact>]
let ``parse F11 function key`` () =
    match HotkeyParser.parse "F11" with
    | Ok parsed ->
        Assert.Equal(KeyModifiers.None, parsed.Modifiers)
        Assert.Equal(LogicalHotkeyKey.Function 11, parsed.Key)
    | Error err -> Assert.True(false, sprintf "Unexpected error: %s" err)

[<Fact>]
let ``parse is case insensitive and trims whitespace`` () =
    match HotkeyParser.parse "  ctrl + shift + p  " with
    | Ok parsed ->
        Assert.Equal(KeyModifiers.Ctrl ||| KeyModifiers.Shift, parsed.Modifiers)
        Assert.Equal(LogicalHotkeyKey.Letter 'P', parsed.Key)
    | Error err -> Assert.True(false, sprintf "Unexpected error: %s" err)

[<Fact>]
let ``parse empty returns error`` () =
    match HotkeyParser.parse "" with
    | Error _ -> Assert.True(true)
    | Ok _ -> Assert.True(false, "Empty input should fail")

[<Fact>]
let ``parse unknown key returns error`` () =
    match HotkeyParser.parse "Win+FakeKey" with
    | Error _ -> Assert.True(true)
    | Ok _ -> Assert.True(false, "Unknown key should fail")

[<Fact>]
let ``format normalizes modifier order`` () =
    let parsed = { Modifiers = KeyModifiers.Shift ||| KeyModifiers.Meta; Key = LogicalHotkeyKey.Letter 'X' }
    let formatted = HotkeyParser.format parsed OsKind.Windows
    Assert.Equal("Win+Shift+X", formatted)

[<Fact>]
let ``format PrintScreen`` () =
    let parsed = { Modifiers = KeyModifiers.None; Key = LogicalHotkeyKey.PrintScreen }
    Assert.Equal("PrintScreen", HotkeyParser.format parsed OsKind.Windows)

[<Fact>]
let ``format Super on Linux`` () =
    let parsed = { Modifiers = KeyModifiers.Meta; Key = LogicalHotkeyKey.Letter 'X' }
    Assert.Equal("Super+X", HotkeyParser.format parsed OsKind.Linux)

let private isDangerousWindows (s: string) =
    match HotkeyParser.parse s with
    | Ok parsed -> HotkeyParser.isDangerous parsed OsKind.Windows
    | Error _ -> false

[<Fact>]
let ``isDangerous detects Ctrl+Alt+Delete`` () =
    Assert.True(isDangerousWindows "Ctrl+Alt+Delete")
    Assert.True(isDangerousWindows "Win+L")
    Assert.True(isDangerousWindows "Alt+Tab")

[<Fact>]
let ``isDangerous false for normal hotkeys`` () =
    Assert.False(isDangerousWindows "PrintScreen")
    Assert.False(isDangerousWindows "Win+Shift+X")
    Assert.False(isDangerousWindows "Ctrl+Alt+S")

[<Fact>]
let ``isDangerous blocks TTY switch on Linux`` () =
    let parsed = { Modifiers = KeyModifiers.Ctrl ||| KeyModifiers.Alt; Key = LogicalHotkeyKey.Function 1 }
    Assert.True(HotkeyParser.isDangerous parsed OsKind.Linux)
