# Ghi chú nộp Store (ngoài Store listings)

## Restricted capability: runFullTrust (bản ngắn)
Dán vào Submission options → Restricted capabilities → ô giải trình runFullTrust (tiếng Anh).

```
F-Shot is a Win32 desktop screenshot tool (.NET/Avalonia) packaged as MSIX, so runFullTrust is required to run. It is used for multi-monitor screen capture, a global hotkey, a tray icon and clipboard access. No network access, no data collection, no drivers or services. Open source (MIT): github.com/thatislg/FShot
```

## Notes for certification
Dán vào Submission options → Notes for certification (tiếng Anh).

```
F-Shot is a desktop screenshot and annotation utility built on .NET and Avalonia, packaged with the Windows Application Packaging Project. It requires runFullTrust to:
1. Register a global capture hotkey: PrintScreen via a low-level keyboard hook (WH_KEYBOARD_LL) and other hotkeys via RegisterHotKey. The hook only checks for the configured hotkey; keystrokes are not stored or transmitted.
2. Capture the screen with Windows.Graphics.Capture (GDI fallback) across multiple monitors.
3. Show a system tray icon and copy images to the clipboard.
4. Save screenshots to a user-selected folder (default Pictures).
"Start with Windows" uses the windows.startupTask extension and is off by default.
The app makes no network connections and collects no data.

How to test: launch F-Shot (it starts in the system tray), press PrintScreen, drag to select an area, draw an arrow, then press Ctrl+C to copy or Ctrl+S to save. Right-click the tray icon for Settings and About.
```

## Phân loại & cài đặt khác (gợi ý)
- Category: **Utilities & tools** (Productivity cũng được).
- Age rating (IARC): không có nội dung bạo lực/người dùng tương tác/mua hàng → thường ra **3+ / Everyone**.
- Ảnh chụp: ít nhất 1, khuyến nghị 4–6 ảnh 1920×1080 (overlay chọn vùng, thanh công cụ chú thích, cửa sổ Settings, menu khay, ảnh đã ghim). Chụp riêng cho mỗi ngôn ngữ nếu được.
- Pricing: Free · Markets: tất cả.
