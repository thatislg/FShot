module FShot.Platform.Linux.Tests.FShotDbusServiceTests

open FShot.Core.Domain
open FShot.Platform.Linux.Dbus
open Xunit

[<Fact>]
let ``commandName trả về đúng tên method D-Bus`` () =
    Assert.Equal("GuiCapture", FShotDbusProtocol.commandName FShotDbusProtocol.GuiCapture)
    Assert.Equal("FullScreenCapture", FShotDbusProtocol.commandName FShotDbusProtocol.FullScreenCapture)
    Assert.Equal("OpenConfig", FShotDbusProtocol.commandName FShotDbusProtocol.OpenConfig)
    Assert.Equal("OpenLauncher", FShotDbusProtocol.commandName FShotDbusProtocol.OpenLauncher)

[<Fact>]
let ``methodToCommand ánh xạ đúng và trả None cho method lạ`` () =
    Assert.Equal(Some FShotDbusProtocol.GuiCapture, FShotDbusProtocol.methodToCommand "GuiCapture")
    Assert.Equal(Some FShotDbusProtocol.FullScreenCapture, FShotDbusProtocol.methodToCommand "FullScreenCapture")
    Assert.Equal(Some FShotDbusProtocol.OpenConfig, FShotDbusProtocol.methodToCommand "OpenConfig")
    Assert.Equal(Some FShotDbusProtocol.OpenLauncher, FShotDbusProtocol.methodToCommand "OpenLauncher")
    Assert.Equal(None, FShotDbusProtocol.methodToCommand "NotAMethod")

[<Fact>]
let ``commandToHotkeyAction ánh xạ capture và trả None cho config/launcher`` () =
    Assert.Equal(Some HotkeyAction.CaptureGui, FShotDbusProtocol.commandToHotkeyAction FShotDbusProtocol.GuiCapture)
    Assert.Equal(Some HotkeyAction.CaptureFullScreen, FShotDbusProtocol.commandToHotkeyAction FShotDbusProtocol.FullScreenCapture)
    Assert.Equal(None, FShotDbusProtocol.commandToHotkeyAction FShotDbusProtocol.OpenConfig)
    Assert.Equal(None, FShotDbusProtocol.commandToHotkeyAction FShotDbusProtocol.OpenLauncher)

[<Fact>]
let ``busName và objectPath đúng theo đặc tả`` () =
    Assert.Equal("org.fshot.FShot", FShotDbusProtocol.busName)
    Assert.Equal("/org/fshot/FShot", FShotDbusProtocol.objectPath)
