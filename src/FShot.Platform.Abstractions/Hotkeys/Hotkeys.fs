namespace FShot.Platform.Abstractions.Hotkeys

open System
open FShot.Core.Domain

/// Cờ phím bổ trợ trung lập (đa nền tảng).
/// `Win` / `Super` / `Meta` / `Cmd` đều ánh xạ về cờ `Meta`.
[<Flags>]
type KeyModifiers =
    | None = 0
    | Ctrl = 1
    | Shift = 2
    | Alt = 4
    | Meta = 8

/// Phím logic trung lập (đa nền tảng), không gắn mã phím ảo của OS nào.
/// Xem tài liệu 02_03_SharedServices.md, mục 1.1.
type LogicalHotkeyKey =
    | PrintScreen
    | Pause
    | Insert
    | Delete
    | Home
    | End
    | PageUp
    | PageDown
    | ArrowLeft
    | ArrowRight
    | ArrowUp
    | ArrowDown
    | Space
    | Enter
    | Escape
    | Tab
    | Backspace
    /// 'A' .. 'Z'
    | Letter of char
    /// 0 .. 9
    | Digit of int
    /// F1 .. F24
    | Function of int

/// Kết quả parse một phím nóng trung lập: modifiers + phím logic.
type ParsedHotkey = {
    Modifiers: KeyModifiers
    Key: LogicalHotkeyKey
}

/// Một phím nóng gắn với hành động cần đăng ký.
type HotkeyBinding = {
    Action: HotkeyAction
    Parsed: ParsedHotkey
}

/// Trạng thái đăng ký phím nóng toàn cục.
/// Xem tài liệu 01_02_CoreContracts.md, mục 4.
type HotkeyRegistrationStatus =
    /// Đăng ký thành công toàn bộ phím cấu hình.
    | Registered
    /// Một số tổ hợp bị OS/ứng dụng khác chiếm; kèm (Action, key gốc, lý do).
    | PartiallyRegistered of failedKeys: (HotkeyAction * string * string) list
    /// Quyền quản lý tổ hợp phím do Desktop Portal nắm giữ (Wayland GlobalShortcuts).
    | DelegatedToDesktopPortal
    /// Môi trường không hỗ trợ đăng ký từ app (cần user gán lệnh trong cài đặt hệ thống).
    | UnsupportedByEnvironment of reason: string

/// Hợp đồng đăng ký phím nóng toàn cục (đa nền tảng).
/// Xem tài liệu 01_02_CoreContracts.md, mục 4.
type IGlobalHotkeyService =
    inherit IDisposable

    /// Bắt đầu lắng nghe các tổ hợp phím và gọi `onTriggered` khi kích hoạt.
    abstract Start: bindings: HotkeyBinding list * onTriggered: (HotkeyAction -> unit) -> HotkeyRegistrationStatus

    /// Cập nhật danh sách phím nóng (dynamic rebinding) mà không cần khởi động lại daemon.
    abstract UpdateBindings: bindings: HotkeyBinding list -> HotkeyRegistrationStatus

    /// Dừng lắng nghe và giải phóng tài nguyên nền tảng.
    abstract Stop: unit -> unit
