namespace FShot.Platform.Linux.Dbus

open System
open System.Threading.Tasks
open FShot.Core.Domain
open Tmds.DBus.Protocol

/// Các hàm thuần của D-Bus service `org.fshot.FShot` — tách riêng để unit-test.
module FShotDbusProtocol =

    /// Tên bus mà daemon F-Shot đăng ký.
    let busName = "org.fshot.FShot"

    /// Object path đăng ký các method của F-Shot.
    let objectPath = "/org/fshot/FShot"

    /// Interface D-Bus của F-Shot.
    let interfaceName = "org.fshot.FShot"

    /// Lệnh mà daemon nhận được qua D-Bus (tương đương CLI / tray).
    type Command =
        | GuiCapture
        | FullScreenCapture
        | OpenConfig
        | OpenLauncher

    /// Tên method D-Bus chuẩn của từng command.
    let commandName (cmd: Command) : string =
        match cmd with
        | GuiCapture -> "GuiCapture"
        | FullScreenCapture -> "FullScreenCapture"
        | OpenConfig -> "OpenConfig"
        | OpenLauncher -> "OpenLauncher"

    /// Ánh xạ tên method D-Bus → Command (None nếu method lạ).
    let methodToCommand (name: string) : Command option =
        match name with
        | "GuiCapture" -> Some GuiCapture
        | "FullScreenCapture" -> Some FullScreenCapture
        | "OpenConfig" -> Some OpenConfig
        | "OpenLauncher" -> Some OpenLauncher
        | _ -> None

    /// Ánh xạ Command → HotkeyAction (None cho các lệnh không phải capture: OpenConfig/OpenLauncher).
    let commandToHotkeyAction (cmd: Command) : HotkeyAction option =
        match cmd with
        | GuiCapture -> Some HotkeyAction.CaptureGui
        | FullScreenCapture -> Some HotkeyAction.CaptureFullScreen
        | OpenConfig -> None
        | OpenLauncher -> None

/// Adapter D-Bus của chính F-Shot (`FR-SYS-015`): đăng ký bus name `org.fshot.FShot`
/// tại `/org/fshot/FShot` với các method `GuiCapture()`, `FullScreenCapture()`,
/// `OpenConfig()`, `OpenLauncher()` — cho phép gọi qua `dbus-send` / `gdbus` lẫn D-Bus Activation.
///
/// Callback `dispatch` được inject từ tầng trên (factory), chịu trách nhiệm marshal sang
/// Avalonia UI thread và chuyển tới đúng handler capture (để tránh phụ thuộc ngược vào FShot.UI).
/// Xem tài liệu 06_03_WaylandOverlayAndShortcuts.md, mục 2.2.
type FShotDbusService(dispatch: FShotDbusProtocol.Command -> unit) =

    let path = FShotDbusProtocol.objectPath
    let iface = FShotDbusProtocol.interfaceName

    /// Gửi reply rỗng (signature trống) cho method call thành công.
    let replyEmpty (context: MethodContext) =
        let writer = context.CreateReplyWriter(null)
        let message = writer.CreateMessage()
        context.Reply(message)

    interface IPathMethodHandler with
        member _.Path = path
        member _.HandlesChildPaths = false
        member _.HandleMethodAsync(context) =
            let message = context.Request
            try
                if not (String.Equals(message.InterfaceAsString, iface, StringComparison.Ordinal)) then
                    context.ReplyUnknownMethodError()
                else
                    match FShotDbusProtocol.methodToCommand message.MemberAsString with
                    | Some cmd ->
                        // Dispatch trên thread của caller (factory đã marshal sang UI thread).
                        dispatch cmd
                        replyEmpty context
                    | None ->
                        context.ReplyUnknownMethodError()
            with _ ->
                // Lỗi nội bộ: trả về error reply chuẩn thay vì làm sập D-Bus reader.
                context.ReplyError(iface, "org.fshot.FShot.InternalError")
            ValueTask.CompletedTask

    /// Đăng ký method handler + yêu cầu bus name `org.fshot.FShot`. Trả về false nếu thất bại
    /// (ví dụ bus name đã bị tiến trình khác chiếm).
    member this.Start(connection: DBusConnection) : bool =
        try
            connection.AddMethodHandler(this :> IPathMethodHandler)
            connection.TryRequestNameAsync(FShotDbusProtocol.busName, RequestNameOptions.Default).GetAwaiter().GetResult()
        with _ ->
            false

    /// Gỡ method handler và nhả bus name (dùng khi shutdown).
    member this.Stop(connection: DBusConnection) =
        try connection.RemoveMethodHandler(path) with _ -> ()
        try connection.ReleaseNameAsync(FShotDbusProtocol.busName).GetAwaiter().GetResult() |> ignore with _ -> ()
