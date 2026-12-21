namespace FShot.Platform.Linux.Wayland

open System
open System.Collections.Generic
open System.Threading.Tasks
open Avalonia.Threading
open FShot.Core.Domain
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Platform
open FShot.Platform.Common.Hotkeys
open FShot.Platform.Linux.Dbus
open Tmds.DBus.Protocol

/// Các hàm thuần của `org.freedesktop.portal.GlobalShortcuts` — tách riêng để unit-test.
module WaylandPortalHotkeyProtocol =

    /// Bus name của xdg-desktop-portal (mọi interface portal đều qua bus name này).
    let portalDestination = "org.freedesktop.portal.Desktop"
    let portalPath = "/org/freedesktop/portal/desktop"
    let interfaceName = "org.freedesktop.portal.GlobalShortcuts"

    /// Ánh xạ `HotkeyAction` → shortcut id cố định dùng với `BindShortcuts`.
    let shortcutIdOfAction (action: HotkeyAction) : string =
        match action with
        | HotkeyAction.CaptureGui -> "capture-gui"
        | HotkeyAction.CaptureFullScreen -> "capture-fullscreen"
        | HotkeyAction.CaptureScreenAtCursor -> "capture-cursor-screen"

    /// Ánh xạ ngược shortcut id → `HotkeyAction` (None nếu id lạ).
    let shortcutIdToAction (id: string) : HotkeyAction option =
        match id with
        | "capture-gui" -> Some HotkeyAction.CaptureGui
        | "capture-fullscreen" -> Some HotkeyAction.CaptureFullScreen
        | "capture-cursor-screen" -> Some HotkeyAction.CaptureScreenAtCursor
        | _ -> None

    /// Mô tả ngắn (tiếng Anh) hiển thị trong cài đặt phím tắt của Desktop Environment.
    let descriptionOfAction (action: HotkeyAction) : string =
        match action with
        | HotkeyAction.CaptureGui -> "Capture screenshot (GUI)"
        | HotkeyAction.CaptureFullScreen -> "Capture full screen"
        | HotkeyAction.CaptureScreenAtCursor -> "Capture screen at cursor"

    /// `preferred_trigger` gợi ý cho portal (dùng phím đã cấu hình, chuẩn hóa nhãn `Super` trên Linux).
    let preferredTriggerOf (binding: HotkeyBinding) : string =
        HotkeyParser.format binding.Parsed OsKind.Linux

    /// Dựng map `shortcut_id → (description, preferred_trigger)` từ danh sách binding đã lọc.
    let buildShortcutDescriptors (bindings: HotkeyBinding list) : (string * HotkeyAction * string * string) list =
        bindings
        |> List.map (fun b ->
            let id = shortcutIdOfAction b.Action
            (id, b.Action, descriptionOfAction b.Action, preferredTriggerOf b))

    /// Dựng danh sách `(shortcut_id, a{sv})` cho `BindShortcuts` (kiểu `a(sa{sv})`).
    let buildShortcutDicts (bindings: HotkeyBinding list) : (string * Dictionary<string, VariantValue>) list =
        buildShortcutDescriptors bindings
        |> List.map (fun (id, _, description, trigger) ->
            let dict = Dictionary<string, VariantValue>()
            dict["description"] <- VariantValue.String(description)
            dict["preferred_trigger"] <- VariantValue.String(trigger)
            (id, dict))

/// Sự kiện `Activated` nhận từ portal khi người dùng bấm phím tắt.
type GlobalShortcutsActivated =
    {
      SessionHandle: string
      ShortcutId: string
      Timestamp: uint64
    }

/// Phím tắt toàn cục trên Wayland qua `org.freedesktop.portal.GlobalShortcuts`.
///
/// Cơ chế 1 trong chiến lược phím tắt kép (xem 06_03_WaylandOverlayAndShortcuts.md, mục 2.1):
/// `CreateSession` (2 pha: reply `o` là request handle, `session_handle` trả về qua signal
/// `Request::Response` trong `results["session_handle"]`) → `BindShortcuts` cho 3 id cố định,
/// rồi lắng nghe signal `Activated(session_handle, shortcut_id, timestamp, options)` trên object
/// path của session để gọi `onTriggered` trên Avalonia UI thread.
type WaylandPortalHotkeyService() =

    let mutable connection: DBusConnection option = None
    let mutable sessionHandle: string option = None
    let mutable watchers: IDisposable list = []
    let mutable triggeredCallback: (HotkeyAction -> unit) option = None
    let mutable disposed = false
    // Danh sách phím đã bind gần nhất, để bỏ qua re-bind khi phím không đổi.
    let mutable currentBindings: HotkeyBinding list option = None

    /// Marshal `onTriggered` sang Avalonia UI thread (D-Bus reader thread không phải UI thread).
    let dispatchAction (action: HotkeyAction) =
        match triggeredCallback with
        | None -> ()
        | Some cb ->
            try
                Dispatcher.UIThread.InvokeAsync(Action(fun () -> cb action)) |> ignore
            with _ ->
                ()

    /// Gọi `CreateSession` (2 pha) → trả về object path session (None nếu thất bại).
    /// Lưu ý: `Execute` đã chèn `handle_token`; session handle lấy từ `results["session_handle"]`.
    let createSession (conn: DBusConnection) : string option =
        try
            let executor = PortalRequestExecutor(conn)
            let opts = Dictionary<string, VariantValue>()
            opts["session_handle_token"] <- VariantValue.String("fshot_session_" + Guid.NewGuid().ToString("N"))
            let resp =
                executor.Execute(
                    "CreateSession",
                    WaylandPortalHotkeyProtocol.interfaceName,
                    "a{sv}",
                    PortalRequestArgs.Options opts,
                    10000)
            if resp.Code <> 0u then None
            else
                match resp.Results.TryGetValue("session_handle") with
                | true, value ->
                    let handle = value.GetString()
                    if String.IsNullOrEmpty handle then None else Some handle
                | _ -> None
        with _ ->
            None

    /// Gọi `BindShortcuts` cho session đang mở (2 pha). Trả về Ok khi portal chấp nhận (code 0).
    let bindShortcuts (conn: DBusConnection) (session: string) (bindings: HotkeyBinding list) : Result<unit, string> =
        try
            let shortcuts = WaylandPortalHotkeyProtocol.buildShortcutDicts bindings
            let opts = Dictionary<string, VariantValue>()
            let executor = PortalRequestExecutor(conn)
            let resp =
                executor.Execute(
                    "BindShortcuts",
                    WaylandPortalHotkeyProtocol.interfaceName,
                    "oa(sa{sv})sa{sv}",
                    PortalRequestArgs.SessionShortcutsAndOptions(session, shortcuts, "", opts),
                    10000)
            match PortalProtocol.mapResponseCode resp.Code with
            | Ok () -> Ok ()
            | Error e -> Error(sprintf "%A" e)
        with ex ->
            Error ex.Message

    /// Đăng ký lắng nghe signal `Activated` trên object path của session.
    let watchActivated (conn: DBusConnection) (session: string) : IDisposable =
        let reader =
            MessageValueReader<GlobalShortcutsActivated>(fun m _state ->
                let r = m.GetBodyReader()
                let handle = r.ReadObjectPathAsString()
                let shortcutId = r.ReadString()
                let timestamp = r.ReadUInt64()
                { SessionHandle = handle; ShortcutId = shortcutId; Timestamp = timestamp })

        let handler =
            Action<Notification<GlobalShortcutsActivated>>(fun n ->
                if n.HasValue then
                    match WaylandPortalHotkeyProtocol.shortcutIdToAction n.Value.ShortcutId with
                    | Some action -> dispatchAction action
                    | None -> ())

        conn.WatchSignalAsync(
            WaylandPortalHotkeyProtocol.portalDestination,
            session,
            WaylandPortalHotkeyProtocol.interfaceName,
            "Activated",
            reader,
            handler,
            ObserverFlags.None,
            false,
            null)
        |> fun vt -> vt.GetAwaiter().GetResult()

    /// Thực hiện toàn bộ handshake portal (CreateSession → BindShortcuts → watch Activated)
    /// và cập nhật state. Phải chạy TRÊN THREADPOOL (không có SynchronizationContext của Avalonia),
    /// vì `PortalRequestExecutor.Execute` await synchronously — nếu chạy trên UI thread sẽ deadlock
    /// (continuation của `WatchSignalAsync`/`CallMethodAsync` chờ UI thread trong khi UI thread đang block).
    let startInternal (conn: DBusConnection) (bindings: HotkeyBinding list) : HotkeyRegistrationStatus =
        match createSession conn with
        | None ->
            HotkeyRegistrationStatus.UnsupportedByEnvironment "GlobalShortcuts portal không khả dụng"
        | Some session ->
            match bindShortcuts conn session bindings with
            | Error reason ->
                HotkeyRegistrationStatus.UnsupportedByEnvironment(sprintf "BindShortcuts thất bại: %s" reason)
            | Ok () ->
                connection <- Some conn
                sessionHandle <- Some session
                watchers <- [ watchActivated conn session ]
                currentBindings <- Some bindings
                HotkeyRegistrationStatus.DelegatedToDesktopPortal

    let stopInternal () =
        if not disposed then
            disposed <- true
            for w in watchers do
                try w.Dispose() with _ -> ()
            watchers <- []
            sessionHandle <- None
            currentBindings <- None
            triggeredCallback <- None
            // KHÔNG dispose connection ở đây — DbusConnectionManager sở hữu singleton dùng chung.

    interface IGlobalHotkeyService with
        member this.Start(bindings, onTriggered) =
            if disposed then
                HotkeyRegistrationStatus.UnsupportedByEnvironment "disposed"
            else
                triggeredCallback <- Some onTriggered
                match DbusConnectionManager.getConnection () with
                | Error reason ->
                    HotkeyRegistrationStatus.UnsupportedByEnvironment reason
                | Ok conn ->
                    // Chạy handshake trên threadpool để tránh deadlock async-over-sync trên UI thread.
                    Task.Run(fun () -> startInternal conn bindings).GetAwaiter().GetResult()

        member this.UpdateBindings(bindings) =
            if disposed then
                HotkeyRegistrationStatus.UnsupportedByEnvironment "disposed"
            else
                match connection, sessionHandle with
                | Some conn, Some session ->
                    // Bỏ qua re-bind nếu phím không đổi: mỗi lần gọi BindShortcuts, portal
                    // (GNOME) lại hiện dialog shortcut hệ thống, nên chỉ gọi khi phím thực sự
                    // thay đổi — tránh mở lại setting khi lưu setting khác (màu, ngôn ngữ...).
                    if currentBindings = Some bindings then
                        HotkeyRegistrationStatus.DelegatedToDesktopPortal
                    else
                        // Chạy BindShortcuts trên threadpool (giống Start/startInternal) để tránh
                        // deadlock async-over-sync trên UI thread: PortalRequestExecutor.Execute
                        // block bằng GetAwaiter().GetResult(), nếu chạy trên UI thread (từ Settings)
                        // sẽ đứng hình và không xử lý được sự kiện đóng cửa sổ.
                        let result =
                            Task.Run(fun () -> bindShortcuts conn session bindings)
                                .GetAwaiter().GetResult()
                        match result with
                        | Ok () ->
                            currentBindings <- Some bindings
                            HotkeyRegistrationStatus.DelegatedToDesktopPortal
                        | Error reason -> HotkeyRegistrationStatus.UnsupportedByEnvironment reason
                | _ ->
                    HotkeyRegistrationStatus.UnsupportedByEnvironment "not started"

        member this.Stop() = stopInternal ()

        member this.Dispose() = stopInternal ()
