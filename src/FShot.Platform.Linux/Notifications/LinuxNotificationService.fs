namespace FShot.Platform.Linux.Notifications

open FShot.Platform.Abstractions.Notifications
open Tmds.DBus.Protocol

/// Thông báo hệ thống qua D-Bus `org.freedesktop.Notifications`, fallback sang `INotificationService`
/// (Avalonia NotificationWindow) khi không có notification daemon (tiling WM).
/// Xem tài liệu 04_04_NotificationsClipboardAndExplorer.md, mục 1.
type LinuxNotificationService(fallback: INotificationService option) =

    let tryDbusNotify (payload: NotificationPayload) : bool =
        try
            use connection = new DBusConnection(DBusAddress.Session)
            connection.ConnectAsync().GetAwaiter().GetResult()

            let writer = connection.GetMessageWriter()
            writer.WriteMethodCallHeader(
                "org.freedesktop.Notifications",
                "/org/freedesktop/Notifications",
                "org.freedesktop.Notifications",
                "Notify",
                "susssasa{sv}i",
                MessageFlags.None)
            writer.WriteString("F-Shot")             // app_name
            writer.WriteUInt32(0u)                  // replaces_id
            writer.WriteString("org.fshot.FShot")    // app_icon
            writer.WriteString(payload.Title)        // summary
            writer.WriteString(payload.Body)         // body

            // actions (as): khi có SavedFilePath, đính kèm action "default".
            let actions =
                match payload.SavedFilePath with
                | Some _ -> [| "default"; "Mở thư mục" |]
                | None -> Array.empty<string>
            writer.WriteArray(actions)

            // hints (a{sv}): urgency.
            let urgency = if payload.IsError then 2uy else 1uy
            writer.WriteDictionary([| System.Collections.Generic.KeyValuePair("urgency", VariantValue.Byte(urgency)) |])

            writer.WriteInt32(4000)                  // expire_timeout

            let message = writer.CreateMessage()
            connection.CallMethodAsync(message).GetAwaiter().GetResult()
            true
        with _ ->
            false

    interface INotificationService with
        member _.Show(payload) =
            if not (tryDbusNotify payload) then
                fallback |> Option.iter (fun f -> f.Show payload)
