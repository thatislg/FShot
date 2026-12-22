namespace FShot.Platform.MacOS.Environment

open System
open System.IO
open System.Reflection
open System.Xml.Linq
open FShot.Platform.Abstractions.Paths

/// Hỗ trợ phát hiện cách đóng gói `.app` bundle, trạng thái sandbox và phiên bản trên macOS.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 1.2.
module MacPackageDetection =

    /// Phân loại `MacAppBundle` vs `Unpackaged` dựa trên đường dẫn thực thi.
    let detectPackagingKind (processPath: string) : PackagingKind =
        if MacEnvironmentDetector.isAppBundlePath processPath then
            PackagingKind.MacAppBundle
        else
            PackagingKind.Unpackaged

    /// Kiểm tra sandbox qua biến môi trường `APP_SANDBOX_CONTAINER_ID`.
    let isSandboxed (sandboxContainerId: string) : bool =
        MacEnvironmentDetector.isSandboxedFromEnv sandboxContainerId

    /// Suy ra đường dẫn `<Name>.app/Contents/Info.plist` từ đường dẫn thực thi bên trong `*.app/Contents/MacOS/`.
    let tryFindInfoPlistPath (processPath: string) : string option =
        if not (MacEnvironmentDetector.isAppBundlePath processPath) then
            None
        else
            let full =
                try Path.GetFullPath(processPath)
                with _ -> processPath

            let mutable current =
                try Path.GetDirectoryName(full)
                with _ -> null

            let mutable result = None

            while result.IsNone && not (String.IsNullOrEmpty current) do
                let name = Path.GetFileName(current)
                let parent = Path.GetDirectoryName(current)

                if name.Equals("MacOS", StringComparison.OrdinalIgnoreCase)
                   && not (String.IsNullOrEmpty parent)
                   && Path.GetFileName(parent).Equals("Contents", StringComparison.OrdinalIgnoreCase) then
                    result <- Some(Path.Combine(parent, "Info.plist"))
                else
                    current <- parent

            result

    /// Đọc `CFBundleShortVersionString` từ nội dung XML của `Info.plist`.
    let tryParseBundleShortVersionFromXml (xml: string) : string option =
        if String.IsNullOrWhiteSpace xml then
            None
        else
            try
                let doc = XDocument.Parse(xml)
                match doc.Root with
                | null -> None
                | root ->
                    match root.Element(XName.Get "dict") with
                    | null -> None
                    | dict ->
                        let elements = dict.Elements() |> Seq.toArray
                        let mutable found = None
                        let mutable i = 0

                        while found.IsNone && i + 1 < elements.Length do
                            let el = elements.[i]
                            let next = elements.[i + 1]

                            if el.Name.LocalName = "key"
                               && el.Value.Trim() = "CFBundleShortVersionString"
                               && next.Name.LocalName = "string" then
                                let v = next.Value.Trim()
                                if not (String.IsNullOrWhiteSpace v) then
                                    found <- Some v

                            i <- i + 1

                        found
            with _ ->
                None

    /// Đọc `CFBundleShortVersionString` từ file `Info.plist` trên đĩa.
    let tryReadBundleShortVersion (infoPlistPath: string) : string option =
        if String.IsNullOrWhiteSpace infoPlistPath || not (File.Exists infoPlistPath) then
            None
        else
            try
                File.ReadAllText(infoPlistPath)
                |> tryParseBundleShortVersionFromXml
            with _ ->
                None

    /// Đọc phiên bản dự phòng từ entry assembly (ưu tiên `AssemblyInformationalVersion`, bỏ metadata `+sha`).
    let fallbackAssemblyVersion () : string =
        try
            let asm = Assembly.GetEntryAssembly()
            if isNull asm then
                "1.0.0"
            else
                let infoAttr = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                if not (isNull infoAttr) && not (String.IsNullOrWhiteSpace infoAttr.InformationalVersion) then
                    let raw = infoAttr.InformationalVersion.Trim()
                    match raw.IndexOf('+') with
                    | idx when idx > 0 -> raw.Substring(0, idx)
                    | _ -> raw
                else
                    let v = asm.GetName().Version
                    if isNull v then
                        "1.0.0"
                    else
                        sprintf "%d.%d.%d" v.Major v.Minor (max 0 v.Build)
        with _ ->
            "1.0.0"

    /// Xác định `DisplayVersion`: ưu tiên `CFBundleShortVersionString` trong `Info.plist`, fallback entry assembly.
    let resolveDisplayVersion (processPath: string) (fallbackVersion: unit -> string) : string =
        match tryFindInfoPlistPath processPath |> Option.bind tryReadBundleShortVersion with
        | Some v -> v
        | None -> fallbackVersion ()

/// Triển khai `IPackageInfo` cho macOS.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 1.2.
type MacPackageInfo(processPath: string, sandboxContainerId: string) =
    let packagingKind = MacPackageDetection.detectPackagingKind processPath
    let isSandboxed = MacPackageDetection.isSandboxed sandboxContainerId
    let infoPlistPath = MacPackageDetection.tryFindInfoPlistPath processPath
    let displayVersion =
        MacPackageDetection.resolveDisplayVersion processPath MacPackageDetection.fallbackAssemblyVersion

    new() =
        let exePath =
            match Environment.ProcessPath with
            | null -> ""
            | p -> p

        let sandboxId =
            match Environment.GetEnvironmentVariable("APP_SANDBOX_CONTAINER_ID") with
            | null -> ""
            | v -> v

        MacPackageInfo(exePath, sandboxId)

    /// Đường dẫn `Info.plist` nếu tiến trình chạy từ bên trong `.app` bundle.
    member _.InfoPlistPath: string option = infoPlistPath

    interface IPackageInfo with
        member _.PackagingKind = packagingKind
        member _.IsSandboxed = isSandboxed
        member _.DisplayVersion = displayVersion
