namespace FShot.Platform.Common.Config

open System
open System.IO
open System.Threading
open FShot.Core.Domain
open FShot.Platform.Abstractions.Paths

/// Lỗi khi đọc / ghi cấu hình. Tầng UI dịch sang câu hiển thị theo ngôn ngữ (11_13, mục 3.4).
type ConfigError =
    /// Không ghi được config.json (kèm thông điệp lỗi hệ thống).
    | WriteFailed of detail: string
    /// File cấu hình nguồn không tồn tại.
    | SourceNotFound of path: string
    /// File cấu hình nguồn không phải JSON hợp lệ.
    | InvalidJson of path: string
    /// Lỗi khác khi xử lý cấu hình.
    | ProcessFailed of detail: string
    /// Không ghi được cấu hình mặc định.
    | ResetFailed of detail: string

/// Mô-đun đọc và ghi cấu hình người dùng tại đường dẫn chuẩn của từng hệ điều hành.
/// Đường dẫn mặc định được cấp qua `IPlatformPaths` (XDG trên Linux, %APPDATA% trên Windows).
/// Xem tài liệu 07_04_FileStore.md, 10_08_ConfigStore.md và 02_02_ConfigAndMigration.md.
module ConfigStore =

    /// Điểm tiêm `IPlatformPaths` (do Composition Root gọi một lần khi khởi động).
    let mutable private platformPaths: IPlatformPaths option = None

    /// Gắn đường dẫn chuẩn của nền tảng. Gọi trước khi dùng các hàm đường dẫn mặc định.
    let initialize (paths: IPlatformPaths) =
        platformPaths <- Some paths

    /// Fallback an toàn khi `initialize` chưa được gọi (dùng SpecialFolder.ApplicationData,
    /// tương đương `~/.config` trên Linux và `%APPDATA%` trên Windows).
    let private fallbackConfigDir =
        let appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        Path.Combine(appData, "FShot")

    /// Thư mục cấu hình chuẩn (từ IPlatformPaths nếu đã cấp, ngược lại fallback).
    let defaultConfigDir () : string =
        match platformPaths with
        | Some p -> p.ConfigDir
        | None -> fallbackConfigDir

    /// Đường dẫn file cấu hình chuẩn.
    let defaultConfigFile () : string =
        match platformPaths with
        | Some p -> p.ConfigFile
        | None -> Path.Combine(fallbackConfigDir, "config.json")

    /// Ghi chuỗi nội dung vào file theo mẫu nguyên tử (Atomic Replace Pattern):
    /// ghi sang file .tmp rồi hoán đổi bằng File.Move(overwrite = true),
    /// chống hỏng file nếu mất điện / crash giữa chừng. Xem 10_08_ConfigStore.md, mục 3.
    let private writeAtomic (filePath: string) (content: string) : unit =
        let dir = Path.GetDirectoryName(filePath)
        if not (String.IsNullOrWhiteSpace dir) && not (Directory.Exists dir) then
            Directory.CreateDirectory(dir) |> ignore

        let tmpPath = filePath + ".tmp"
        use stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)
        use writer = new StreamWriter(stream, Text.Encoding.UTF8)
        writer.Write(content)
        writer.Flush()
        stream.Flush(true) // Đảm bảo dữ liệu đã xuống đĩa (FlushBuffers)
        writer.Dispose()
        stream.Dispose()
        File.Move(tmpPath, filePath, true)

    /// Nạp cấu hình từ đường dẫn chỉ định.
    /// Nếu file chưa tồn tại, tự động tạo file và thư mục cha với cấu hình mặc định.
    /// Nếu file hỏng hoặc lỗi JSON, sao lưu sang .bad rồi fallback an toàn về AppConfig.Default.
    let loadConfigFrom (filePath: string) : AppConfig =
        try
            let dir = Path.GetDirectoryName(filePath)
            if not (String.IsNullOrWhiteSpace dir) && not (Directory.Exists dir) then
                Directory.CreateDirectory(dir) |> ignore

            if not (File.Exists filePath) then
                let defaultConfig = AppConfig.Default
                let json = ConfigJson.serialize defaultConfig
                writeAtomic filePath json
                defaultConfig
            else
                let json = File.ReadAllText(filePath)
                match ConfigJson.deserialize json with
                | Some cfg -> cfg.Normalized()
                | None ->
                    // File JSON lỗi cú pháp hoặc rỗng -> sao lưu hiện trường rồi fallback về Default.
                    try
                        File.Copy(filePath, filePath + ".bad", true)
                    with _ ->
                        ()
                    AppConfig.Default
        with _ ->
            AppConfig.Default

    /// Ghi cấu hình ra file chỉ định với định dạng indented JSON (ghi nguyên tử).
    let saveConfigTo (filePath: string) (config: AppConfig) : unit =
        try
            let json = ConfigJson.serialize (config.Normalized())
            writeAtomic filePath json
        with _ ->
            ()

    /// Nạp cấu hình từ file mặc định.
    let loadConfig () : AppConfig =
        loadConfigFrom (defaultConfigFile ())

    /// Ghi cấu hình vào file mặc định.
    let saveConfig (config: AppConfig) : unit =
        saveConfigTo (defaultConfigFile ()) config

    /// Ghi cấu hình vào file mặc định và báo lỗi chi tiết nếu thất bại (không nuốt exception).
    /// Dùng cho luồng Apply từ cửa sổ Settings để hiển thị thông báo thành công/lỗi cho người dùng.
    let trySaveConfig (config: AppConfig) : Result<unit, ConfigError> =
        try
            let json = ConfigJson.serialize (config.Normalized())
            writeAtomic (defaultConfigFile ()) json
            Ok ()
        with ex ->
            Error (WriteFailed ex.Message)

    /// Nạp snapshot cấu hình từ file mặc định dùng cho OverlayState.
    let loadSnapshot () : ConfigSnapshot =
        (loadConfig()).ToSnapshot()

    /// Nạp snapshot cấu hình từ đường dẫn file chỉ định.
    let loadSnapshotFrom (filePath: string) : ConfigSnapshot =
        (loadConfigFrom filePath).ToSnapshot()

    /// Theo dõi thay đổi file config.json và phát callback sau khoảng debounce (ms).
    /// Đăng ký lắng nghe đồng thời `Changed`, `Created` và `Renamed` để bắt đúng syscall
    /// `rename(2)` (`IN_MOVED_TO`) của Linux inotify khi ghi Atomic Replace `.tmp` → `config.json`.
    /// Trả về IDisposable để hủy theo dõi khi không còn cần (FR-SYS-011).
    /// Callback chạy trên luồng thread-pool; caller chịu trách nhiệm dispatch về UI thread nếu cần.
    let watchConfig (debounceMs: int) (onChanged: unit -> unit) : IDisposable =
        let dir = defaultConfigDir ()
        let watcher = new FileSystemWatcher(dir, "config.json")
        watcher.NotifyFilter <- NotifyFilters.LastWrite ||| NotifyFilters.FileName
        watcher.EnableRaisingEvents <- true

        let mutable debounceTimer: Timer option = None

        let onFileEvent (_: FileSystemEventArgs) =
            // Bỏ qua sự kiện gây ra bởi chính tiến trình F-Shot ghi file .tmp / hoán đổi (debounce).
            match debounceTimer with
            | Some t ->
                t.Dispose()
                debounceTimer <- None
            | None -> ()

            let timer =
                new Timer(
                    (fun _ ->
                        match debounceTimer with
                        | Some t ->
                            t.Dispose()
                            debounceTimer <- None
                        | None -> ()
                        onChanged()),
                    null,
                    debounceMs,
                    Timeout.Infinite)

            debounceTimer <- Some timer

        watcher.Changed.Add(onFileEvent)
        watcher.Created.Add(onFileEvent)
        watcher.Renamed.Add(fun e -> onFileEvent e)

        { new IDisposable with
            member _.Dispose() =
                match debounceTimer with
                | Some t ->
                    t.Dispose()
                    debounceTimer <- None
                | None -> ()
                watcher.Dispose() }

    /// Nạp và xác thực cấu hình từ file nguồn, ghi bản chuẩn hóa sang file đích.
    /// Dùng chung cho import/export; tách tham số đường dẫn để dễ unit-test (FR-SYS-013).
    let transferConfig (sourceFile: string) (targetFile: string) : Result<unit, ConfigError> =
        try
            if not (File.Exists sourceFile) then
                Error (SourceNotFound sourceFile)
            else
                let json = File.ReadAllText(sourceFile)
                match ConfigJson.deserialize json with
                | Some cfg ->
                    saveConfigTo targetFile (cfg.Normalized())
                    Ok ()
                | None ->
                    Error (InvalidJson sourceFile)
        with ex ->
            Error (ProcessFailed ex.Message)

    /// Xuất cấu hình hiện tại ra file JSON tại đường dẫn chỉ định (FR-SYS-013).
    let exportConfigTo (filePath: string) : Result<unit, ConfigError> =
        transferConfig (defaultConfigFile ()) filePath

    /// Nhập cấu hình từ file JSON chỉ định và ghi đè an toàn vào file mặc định (FR-SYS-013).
    let importConfigFrom (filePath: string) : Result<unit, ConfigError> =
        transferConfig filePath (defaultConfigFile ())

    /// Ghi cấu hình mặc định ra file chỉ định (dùng chung cho reset; FR-SYS-014).
    let resetConfigTo (filePath: string) : Result<unit, ConfigError> =
        try
            saveConfigTo filePath AppConfig.Default
            Ok ()
        with ex ->
            Error (ResetFailed ex.Message)

    /// Khôi phục cấu hình về giá trị mặc định của nhà sản xuất (FR-SYS-014).
    let resetConfig () : Result<unit, ConfigError> =
        resetConfigTo (defaultConfigFile ())
