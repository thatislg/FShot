namespace FShot.UI

open FShot.Platform.Abstractions.Platform

/// Cầu nối cho các file biên dịch TRƯỚC `App` (các Window) có thể truy cập `PlatformServices`
/// mà không tạo tham chiếu tới `App` (forward reference), giống pattern `ConfigRuntime`.
module PlatformRuntime =

    let mutable private services: PlatformServices option = None

    /// Composition Root (Program.fs) gọi khi khởi tạo bộ dịch vụ nền tảng duy nhất.
    let initialize (s: PlatformServices) =
        services <- Some s

    /// Truy cập `PlatformServices` hiện hành.
    let current () : PlatformServices =
        match services with
        | Some s -> s
        | None -> failwith "PlatformServices not initialized"
