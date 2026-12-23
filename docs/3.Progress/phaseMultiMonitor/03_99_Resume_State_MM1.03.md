# Resume State — `MM1.03`

---

## Thông tin Session

- **Task vừa hoàn thành:** `MM1.03` — Bổ sung `MultiMonitorCaptureMode` vào `AppConfig` & `ConfigSnapshot`
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM2.01` — Cập nhật `MacScreenEnumerator` điền `PhysicalBounds`
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (chỉ đọc mục `MM2.01`)
  - `src/FShot.Platform.MacOS/Screen/MacScreenEnumerator.fs`
  - `tests/FShot.Platform.MacOS.Tests/MacScreenEnumeratorTests.fs`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.Core/Domain/Config.fs`:
    - Thêm `MultiMonitorCaptureMode: string` vào `ConfigSnapshot` và `AppConfig` (mặc định `"ask"`).
    - Thêm `ConfigDefaults.normalizeMultiMonitorCaptureMode`: `"cursor"` (không phân biệt hoa thường / khoảng trắng) → `"cursor"`, mọi giá trị khác → `"ask"`.
    - Cập nhật `Normalized()`, `ToSnapshot()`, `FromSnapshot()`, `AppConfigJsonConverter.Read` và `Write` (key JSON: `"multiMonitorCaptureMode"`).
  - `tests/FShot.Core.Tests/Domain/ConfigTests.fs`: cập nhật record literals và thêm test deserialize JSON cũ thiếu field, JSON có `"cursor"` / `"  CURSOR "`, giá trị lạ fallback `"ask"`, và roundtrip `ToSnapshot` / `FromSnapshot`.
  - `tests/FShot.UI.Tests/ConfigStoreTests.fs`: bổ sung `MultiMonitorCaptureMode = "ask"` vào record literal `customConfig`.
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux (ghi nhận để cập nhật phase sau):**
  - `AppConfig` và `ConfigSnapshot` có field mới `MultiMonitorCaptureMode: string`. Các code khởi tạo record đầy đủ (không dùng `with`) ở Win32/Linux (nếu có) sẽ cần bổ sung field này.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build FShot.MacOS.slnf -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (sau khi cập nhật `ConfigStoreTests.fs` và rebuild `FShot.UI.Tests`, 0 Errors, 1 warning sẵn có ở `tests/FShot.UI.Tests/Program.fs`)
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Core.Tests/FShot.Core.Tests.fsproj -c Release --no-build --no-restore`: **PASS** (276/276 passed, 0 failed)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Sub-Phase **MM1 (3/3)** đã hoàn thành toàn bộ.
- Bắt đầu Sub-Phase **MM2 — macOS Platform Layer** với `MM2.01`.
- Dùng `/Users/lmo1720/.dotnet/dotnet` (SDK `8.0.425`), thêm `-m:1 --disable-build-servers -p:UsedAvaloniaProducts=` khi build trong sandbox, và `BypassSandbox: true` khi chạy `dotnet test`.
