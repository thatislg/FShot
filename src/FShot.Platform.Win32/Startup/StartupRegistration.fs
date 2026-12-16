namespace FShot.Platform.Win32.Startup

open Microsoft.Win32
open System
open System.Diagnostics
open System.IO
open System.Runtime.InteropServices
open System.Threading.Tasks
open Windows.ApplicationModel

/// Nhận biết F-Shot đang chạy từ gói MSIX (cài từ Store / .msix) hay bản zip/portable.
module PackageInfo =

    [<DllImport("kernel32.dll", CharSet = CharSet.Unicode)>]
    extern int GetCurrentPackageFullName(uint32& packageFullNameLength, char[] packageFullName)

    let private APPMODEL_ERROR_NO_PACKAGE = 15700

    /// true nếu process có package identity (chạy từ gói MSIX).
    let isPackaged : bool =
        try
            let mutable length = 0u
            GetCurrentPackageFullName(&length, null) <> APPMODEL_ERROR_NO_PACKAGE
        with _ ->
            false

    /// Phiên bản hiển thị cho người dùng: lấy từ manifest khi chạy MSIX,
    /// ngược lại lấy từ assembly (Version trong FShot.UI.fsproj). Dạng "1.0.0".
    let displayVersion () : string =
        let fromPackage () =
            let v = Package.Current.Id.Version
            sprintf "%d.%d.%d" v.Major v.Minor v.Build
        let fromAssembly () =
            let asm = System.Reflection.Assembly.GetEntryAssembly()
            if isNull asm then "?"
            else
                let v = asm.GetName().Version
                if isNull v then "?" else sprintf "%d.%d.%d" v.Major v.Minor v.Build
        try
            if isPackaged then fromPackage () else fromAssembly ()
        with _ ->
            fromAssembly ()

/// Đăng ký / hủy đăng ký F-Shot khởi động cùng Windows.
/// Xem tài liệu 10_09_Startup.md.
/// - Bản zip/portable: ghi khóa HKCU\...\Run.
/// - Bản MSIX (Store): ghi HKCU bị ảo hóa trong package nên Windows không đọc; dùng
///   StartupTask khai báo trong Package.appxmanifest (TaskId = `startupTaskId`).
module StartupRegistration =

    /// Phải trùng `<desktop:StartupTask TaskId=...>` trong FShot.Packaging/Package.appxmanifest.
    let startupTaskId = "FShotStartup"

    let private runKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run"
    let private valueName = "FShot"

    /// Lấy đường dẫn thực thi hiện tại của F-Shot.
    /// Ưu tiên `Process.GetCurrentProcess().MainModule.FileName`, fallback về entry assembly.
    let getExecutablePath () : string =
        try
            let processPath = Process.GetCurrentProcess().MainModule.FileName
            if File.Exists processPath then processPath
            else
                let entryAssembly = System.Reflection.Assembly.GetEntryAssembly()
                if isNull entryAssembly then ""
                else entryAssembly.Location
        with _ ->
            ""

    /// Xây dựng command line để ghi vào Registry, kèm cờ chạy nền.
    let buildStartupCommand (exePath: string) : string =
        if String.IsNullOrWhiteSpace exePath then ""
        else sprintf "\"%s\"" exePath

    /// [Registry] Kiểm tra xem F-Shot đã được đăng ký khởi động cùng Windows chưa.
    let private registryIsEnabled () : bool =
        try
            use key = Registry.CurrentUser.OpenSubKey(runKeyPath)
            if isNull key then false
            else
                let value = key.GetValue(valueName)
                not (isNull value)
        with _ ->
            false

    /// [Registry] Đăng ký hoặc hủy đăng ký khởi động cùng Windows.
    let private registrySet (enable: bool) : Result<unit, string> =
        try
            use key = Registry.CurrentUser.OpenSubKey(runKeyPath, true)
            if isNull key then
                Error (sprintf "Registry key not found: HKCU\\%s" runKeyPath)
            elif enable then
                let exePath = getExecutablePath()
                if String.IsNullOrWhiteSpace exePath then
                    Error "Could not determine F-Shot executable path"
                else
                    let command = buildStartupCommand exePath
                    key.SetValue(valueName, command)
                    Ok ()
            else
                key.DeleteValue(valueName, false)
                Ok ()
        with ex ->
            Error (sprintf "Failed to update startup registration: %s" ex.Message)

    /// Chạy một WinRT async trên thread pool rồi chờ kết quả, tránh treo khi gọi từ UI thread (STA).
    let private runSync (f: unit -> Task<'T>) : 'T =
        Task.Run<'T>(Func<Task<'T>>(f)).GetAwaiter().GetResult()

    let private getStartupTask () : StartupTask =
        runSync (fun () -> StartupTask.GetAsync(startupTaskId).AsTask())

    /// [MSIX] Trạng thái StartupTask hiện tại.
    let private packagedState () : StartupTaskState =
        (getStartupTask ()).State

    let private isOnState (state: StartupTaskState) =
        state = StartupTaskState.Enabled || state = StartupTaskState.EnabledByPolicy

    /// [MSIX] Bật / tắt StartupTask.
    let private packagedSet (enable: bool) : Result<unit, string> =
        try
            let startupTask = getStartupTask ()
            if enable then
                match startupTask.State with
                | StartupTaskState.Enabled
                | StartupTaskState.EnabledByPolicy -> Ok ()
                | StartupTaskState.DisabledByUser ->
                    Error "Startup was turned off by the user in Task Manager / Settings > Apps > Startup; turn it on there"
                | StartupTaskState.DisabledByPolicy ->
                    Error "Startup is disabled by group policy"
                | _ ->
                    let state = runSync (fun () -> startupTask.RequestEnableAsync().AsTask())
                    if isOnState state then Ok ()
                    else Error (sprintf "StartupTask could not be enabled (state: %A)" state)
            else
                startupTask.Disable()
                Ok ()
        with ex ->
            Error (sprintf "Failed to update StartupTask: %s" ex.Message)

    /// Kiểm tra xem F-Shot đã được đăng ký khởi động cùng Windows chưa.
    let isStartupEnabled () : bool =
        if PackageInfo.isPackaged then
            try isOnState (packagedState ()) with _ -> false
        else
            registryIsEnabled ()

    /// Đăng ký hoặc hủy đăng ký khởi động cùng Windows.
    /// `enable = true` để đăng ký; `false` để xóa.
    let setStartup (enable: bool) : Result<unit, string> =
        if PackageInfo.isPackaged then packagedSet enable
        else registrySet enable

    /// Đồng bộ trạng thái khởi động cùng Windows với cấu hình.
    /// Nếu `desired` khác với trạng thái hiện tại Registry thì thực hiện thay đổi.
    let syncStartup (desired: bool) : Result<unit, string> =
        let current = isStartupEnabled()
        if current = desired then Ok ()
        else setStartup desired
