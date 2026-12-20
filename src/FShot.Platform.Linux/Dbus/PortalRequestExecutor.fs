namespace FShot.Platform.Linux.Dbus

open System
open System.Collections.Generic
open System.Threading.Tasks
open FShot.Core.Domain
open Tmds.DBus.Protocol

/// Các hàm thuần (pure) của giao thức Portal — tách riêng để unit test được.
module PortalProtocol =

    /// Chuẩn hóa tên sender `:1.142` → `1_142` để tính trước đường dẫn request object.
    let normalizeSender (uniqueName: string) =
        uniqueName.TrimStart(':').Replace('.', '_')

    /// Ánh xạ mã response chuẩn của Portal về `Result`. Xem 06_01_DbusPortalArchitecture.md, mục 2.
    let mapResponseCode (code: uint32) : Result<unit, CaptureError> =
        match code with
        | 0u -> Ok ()
        | 1u -> Error CaptureError.UserCancelled
        | 2u -> Error CaptureError.CaptureApiNotAvailable
        | other -> Error(CaptureError.Unknown(sprintf "Portal response code %d" other))

/// Kết quả Response của xdg-desktop-portal: (code, results).
type PortalResponse =
    {
      Code: uint32
      Results: Dictionary<string, VariantValue>
    }

/// Thân (body) của một method call Portal.
///
/// `MessageWriter` là **ref struct** nên KHÔNG thể truyền qua tham số hàm
/// `MessageWriter -> unit` (vi phạm Common IL, lỗi FS3300). Thay vào đó ta mô tả
/// tham số bằng DU và ghi inline trong `Execute`.
type PortalRequestArgs =
    /// Không có tham số.
    | NoArgs
    /// Một tham số `a{sv}` (options).
    | Options of Dictionary<string, VariantValue>
    /// Tham số `s` (parent_window) rồi `a{sv}` (options).
    | ParentWindowAndOptions of string * Dictionary<string, VariantValue>
    /// `session_handle` (`o`) + danh sách `(shortcut_id, a{sv})` kiểu `a(sa{sv})` + `parent_window` (`s`) + options (`a{sv}`).
    /// Dùng cho `org.freedesktop.portal.GlobalShortcuts.BindShortcuts`.
    | SessionShortcutsAndOptions of string * (string * Dictionary<string, VariantValue>) list * string * Dictionary<string, VariantValue>

/// Thực thi request/response 2 pha của `org.freedesktop.portal.Desktop` chống race condition:
/// đăng ký lắng nghe signal `Request::Response` TRƯỚC khi gọi method (tính trước expectedPath).
/// Xem tài liệu 06_01_DbusPortalArchitecture.md, mục 2.
type PortalRequestExecutor(connection: DBusConnection) =

    let portalDestination = "org.freedesktop.portal.Desktop"
    let portalPath = "/org/freedesktop/portal/desktop"
    let requestInterface = "org.freedesktop.portal.Request"

    /// Thực thi một method Portal. Tự chèn `options["handle_token"] = token` trước khi ghi.
    member _.Execute(methodName: string, interfaceName: string, signature: string, args: PortalRequestArgs, timeoutMs: int) : PortalResponse =
        let token = "fshot_req_" + Guid.NewGuid().ToString("N")
        let sender = PortalProtocol.normalizeSender connection.UniqueName
        let expectedPath = sprintf "/org/freedesktop/portal/desktop/request/%s/%s" sender token

        // 1. Đăng ký signal Response TRƯỚC khi gọi method (chống race).
        let tcs = TaskCompletionSource<PortalResponse>(TaskCreationOptions.RunContinuationsAsynchronously)

        let reader =
            MessageValueReader<PortalResponse>(fun message _state ->
                let r = message.GetBodyReader()
                let code = r.ReadUInt32()
                let results = r.ReadDictionaryOfStringToVariantValue()
                { Code = code; Results = results })

        let handler =
            Action<Notification<PortalResponse>>(fun n ->
                if n.HasValue then
                    tcs.TrySetResult(n.Value) |> ignore
                elif not (isNull n.Exception) then
                    tcs.TrySetException(n.Exception) |> ignore)

        use watch =
            connection.WatchSignalAsync(portalDestination, expectedPath, requestInterface, "Response", reader, handler, ObserverFlags.None, false, null)
            |> fun vt -> vt.GetAwaiter().GetResult()

        // 2. Gọi method, ghi tham số inline (chèn handle_token).
        let writer = connection.GetMessageWriter()
        writer.WriteMethodCallHeader(portalDestination, portalPath, interfaceName, methodName, signature, MessageFlags.None)
        match args with
        | NoArgs -> ()
        | Options opts ->
            opts["handle_token"] <- VariantValue.String(token)
            writer.WriteDictionary(opts)
        | ParentWindowAndOptions (parentWindow, opts) ->
            opts["handle_token"] <- VariantValue.String(token)
            writer.WriteString(parentWindow)
            writer.WriteDictionary(opts)
        | SessionShortcutsAndOptions (session, shortcuts, parentWindow, opts) ->
            opts["handle_token"] <- VariantValue.String(token)
            writer.WriteObjectPath(session)
            let arrayStart = writer.WriteArrayStart(DBusType.Struct)
            for (id, dict) in shortcuts do
                writer.WriteStructureStart()
                writer.WriteString(id)
                writer.WriteDictionary(dict)
            writer.WriteArrayEnd(arrayStart)
            writer.WriteString(parentWindow)
            writer.WriteDictionary(opts)
        let message = writer.CreateMessage()
        connection.CallMethodAsync(message).GetAwaiter().GetResult()

        // 3. Chờ Response (kèm timeout).
        if tcs.Task.Wait(timeoutMs) then
            tcs.Task.Result
        else
            raise (TimeoutException(sprintf "Portal %s timed out" methodName))
