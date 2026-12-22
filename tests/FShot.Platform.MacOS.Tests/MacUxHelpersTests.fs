namespace FShot.Platform.MacOS.Tests

open Xunit
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.MacOS.UX

module MacUxHelpersTests =

    [<Fact>]
    let ``formatShortcutForDisplay uses Apple names and symbols`` () =
        let parsed =
            {
              Modifiers = KeyModifiers.Ctrl ||| KeyModifiers.Alt ||| KeyModifiers.Shift ||| KeyModifiers.Meta
              Key = Letter 'x'
            }

        Assert.Equal("Control+Option+Shift+Cmd+X", MacUxHelpers.formatShortcutForDisplay parsed false)
        Assert.Equal("⌃⌥⇧⌘X", MacUxHelpers.formatShortcutForDisplay parsed true)

    [<Fact>]
    let ``isTemplateMenuBarIconName matches macOS AppKit Template convention`` () =
        Assert.True(MacUxHelpers.isTemplateMenuBarIconName "fshot-menubar-Template.png")
        Assert.True(MacUxHelpers.isTemplateMenuBarIconName "fshot-menubar-Template@2x.png")
        Assert.False(MacUxHelpers.isTemplateMenuBarIconName "fshot-color.png")
        Assert.False(MacUxHelpers.isTemplateMenuBarIconName "")

    [<Fact>]
    let ``recommendedFontFamilies includes Latin Vietnamese and Japanese fallbacks`` () =
        Assert.Contains("Inter", MacUxHelpers.recommendedFontFamilies)
        Assert.Contains("Hiragino Sans", MacUxHelpers.recommendedFontFamilies)
        Assert.True(MacUxHelpers.RecommendedLsUIElement)
