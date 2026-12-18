# Mẫu báo cáo tiến độ (Phase Linux)

> Dùng để ghi lại kết quả thực thi cho từng Task / Epic trong `docs/3.Progress/phaseLinux/Phase1..3/`.

---

## Ngày

YYYY-MM-DD

## Task / Epic

Mã task (ví dụ: `PL1.01`, `PL2.08` — Epic L6)

## Tài liệu thiết kế đối chiếu

- Liên kết tới file trong `docs/2.Design/Phase2/...`

## Nội dung đã làm

- Các file tạo mới / chỉnh sửa trong `src/` và `tests/`.
- Chi tiết kỹ thuật chính đã giải quyết.

## Vấn đề gặp phải & Cách giải quyết

- Vấn đề phát sinh (X11 / Wayland / D-Bus / Multi-target) và hướng xử lý.

## Build / Test / Runtime Verify

- `dotnet build FShot.Linux.slnf`: kết quả.
- `dotnet test FShot.Linux.slnf`: số lượng test pass.
- Kiểm chứng thực tế trên desktop Linux (distro, X11/Wayland) & regression Windows (nếu có).

## Tiếp theo

- Công việc dự kiến kế tiếp.
