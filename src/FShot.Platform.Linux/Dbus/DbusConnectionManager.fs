namespace FShot.Platform.Linux.Dbus

open Tmds.DBus.Protocol

/// Quản lý kết nối Session D-Bus dùng chung (lazy singleton), an toàn khi thiếu D-Bus (container/CI).
/// Xem tài liệu 06_01_DbusPortalArchitecture.md, mục 1.
module DbusConnectionManager =

    let mutable private connection: DBusConnection option = None

    /// Lấy (hoặc tạo) kết nối Session D-Bus. Trả về Error nếu không có session bus.
    let getConnection () : Result<DBusConnection, string> =
        match connection with
        | Some c -> Ok c
        | None ->
            let address = DBusAddress.Session
            if System.String.IsNullOrWhiteSpace address then
                Error "DBUS_SESSION_BUS_ADDRESS không được đặt"
            else
                try
                    let c = new DBusConnection(address)
                    c.ConnectAsync().GetAwaiter().GetResult()
                    connection <- Some c
                    Ok c
                with ex ->
                    Error ex.Message

    /// Đóng và giải phóng kết nối (dùng khi shutdown).
    let dispose () =
        connection |> Option.iter (fun c -> try c.Dispose() with _ -> ())
        connection <- None
