namespace FShot.UI.Logging

open System
open System.IO

/// Logger ghi ra file. Đường dẫn log có thể được cấp qua `initialize` (từ IPlatformPaths.LogDir)
/// hoặc tự fallback an toàn đa nền tảng; nếu filesystem read-only (AppImage squashfs / Flatpak /app)
/// thì chuyển sang no-op thay vì ném ngoại lệ làm sập ứng dụng.
module FShotLog =

    let mutable private logDirOverride: string option = None
    let mutable private cachedLogFile: string option = None

    /// Composition Root gọi ngay đầu `Program.main` với `PlatformServices.Paths.LogDir`.
    let initialize (dir: string) =
        logDirOverride <- Some dir
        cachedLogFile <- None

    /// Thử tạo thư mục và xác minh ghi được; trả về Some(dir) nếu thành công.
    let private tryCreateLogDir (dir: string) : string option =
        try
            Directory.CreateDirectory(dir) |> ignore
            let probe = Path.Combine(dir, ".write_probe")
            File.WriteAllText(probe, "")
            File.Delete(probe)
            Some dir
        with _ ->
            None

    /// Các thư mục log dự phòng theo thứ tự ưu tiên (XDG trước, temp sau).
    let private fallbackCandidates () : string list =
        let xdgState = Environment.GetEnvironmentVariable("XDG_STATE_HOME")
        let xdgCache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME")
        [
          if not (String.IsNullOrWhiteSpace xdgState) then Path.Combine(xdgState, "FShot", "logs")
          if not (String.IsNullOrWhiteSpace xdgCache) then Path.Combine(xdgCache, "FShot", "logs")
          Path.Combine(Path.GetTempPath(), "FShot", "logs")
        ]

    /// Tính đường dẫn file log; None nếu không thể ghi (no-op logger).
    let private computeLogFile () : string option =
        let dirOpt =
            match logDirOverride with
            | Some d -> tryCreateLogDir d
            | None -> fallbackCandidates () |> List.tryPick tryCreateLogDir
        dirOpt |> Option.map (fun d -> Path.Combine(d, "FShot_Current.log"))

    let private logFile () : string option =
        match cachedLogFile with
        | Some f -> Some f
        | None ->
            let f = computeLogFile ()
            cachedLogFile <- f
            f

    /// Xóa log cũ khi khởi động để mỗi lần chạy có log mới.
    let private clearLogOnce () =
        match logFile () with
        | Some f ->
            try
                if File.Exists(f) then File.Delete(f)
            with _ ->
                ()
        | None -> ()

    do clearLogOnce ()

    /// Ghi dòng log có timestamp.
    let write (message: string) =
        let line = sprintf "[%s] %s" (DateTime.Now.ToString("HH:mm:ss.fff")) message
        match logFile () with
        | Some f ->
            try
                File.AppendAllText(f, line + Environment.NewLine)
            with _ ->
                ()
        | None -> ()

    /// Ghi exception chi tiết.
    let writeEx (message: string) (ex: exn) =
        write message
        write (sprintf "EXCEPTION: %s" (ex.ToString()))

    /// Đường dẫn file log hiện tại (rỗng nếu no-op).
    let currentLogFile =
        match logFile () with
        | Some f -> f
        | None -> ""
