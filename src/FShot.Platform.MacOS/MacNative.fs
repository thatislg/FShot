namespace FShot.Platform.MacOS

open System.Runtime.InteropServices

/// P/Invoke layer mỏng gọi vào native shim `libfshot_macos.dylib` (C ABI ổn định).
/// Xem tài liệu 01_01_OverviewAndInheritancePolicy.md, mục 4.
module MacNative =

    [<Literal>]
    let private ShimLibrary = "libfshot_macos"

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_shim_version()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern nativeint fshot_macos_shim_version_string()

    /// Trả về phiên bản C ABI của `libfshot_macos.dylib`.
    let getShimVersion () : int =
        fshot_macos_shim_version ()

    /// Trả về chuỗi phiên bản semver (UTF-8) của `libfshot_macos.dylib`.
    let getShimVersionString () : string =
        let ptr = fshot_macos_shim_version_string ()
        if ptr = 0n then
            ""
        else
            match Marshal.PtrToStringUTF8(ptr) with
            | null -> ""
            | s -> s
