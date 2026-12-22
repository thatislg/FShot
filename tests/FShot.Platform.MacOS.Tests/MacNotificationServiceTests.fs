module FShot.Platform.MacOS.Tests.MacNotificationServiceTests

open Xunit
open FShot.Platform.Abstractions.FileExplorer
open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.Paths
open FShot.Platform.MacOS.Environment
open FShot.Platform.MacOS.Notifications

type private FakePackageInfo(kind: PackagingKind) =
    interface IPackageInfo with
        member _.PackagingKind = kind
        member _.IsSandboxed = false
        member _.DisplayVersion = "1.0.0"

type private SpyNotificationService() =
    let mutable received: NotificationPayload list = []
    member _.Received = received
    interface INotificationService with
        member _.Show(payload) = received <- received @ [ payload ]

type private SpyFileExplorer() =
    let mutable revealed: string list = []
    member _.Revealed = revealed
    interface IFileExplorerService with
        member _.OpenFolder(_) = false
        member _.RevealFile(filePath) =
            revealed <- revealed @ [ filePath ]
            true
        member _.OpenUrl(_) = false

let private samplePayload =
    {
      Title = "FShot"
      Body = "Đã lưu ảnh chụp"
      SavedFilePath = Some "/Users/alice/Pictures/shot.png"
      IsError = false
    }

[<Fact>]
let ``MacNotificationService skips native init and uses fallback when Unpackaged`` () =
    let fallback = SpyNotificationService()
    let explorer = SpyFileExplorer()
    let mutable initCalled = false
    let mutable showCalled = false

    let svc =
        MacNotificationService(
            FakePackageInfo(PackagingKind.Unpackaged),
            fallback,
            explorer,
            (fun _ -> initCalled <- true; true),
            (fun _ _ _ -> showCalled <- true; true)
        )

    Assert.False(svc.IsNativeEnabled)
    Assert.False(initCalled)

    (svc :> INotificationService).Show(samplePayload)
    Assert.False(showCalled)
    Assert.Equal<NotificationPayload list>([ samplePayload ], fallback.Received)

[<Fact>]
let ``MacNotificationService uses native backend on MacAppBundle and reveals clicked file`` () =
    let fallback = SpyNotificationService()
    let explorer = SpyFileExplorer()
    let mutable clickCallback: (string -> unit) option = None
    let mutable shown: (string * string * string option) option = None

    let svc =
        MacNotificationService(
            FakePackageInfo(PackagingKind.MacAppBundle),
            fallback,
            explorer,
            (fun cb -> clickCallback <- Some cb; true),
            (fun title body path -> shown <- Some(title, body, path); true)
        )

    Assert.True(svc.IsNativeEnabled)
    (svc :> INotificationService).Show(samplePayload)

    Assert.Equal(Some(samplePayload.Title, samplePayload.Body, samplePayload.SavedFilePath), shown)
    Assert.Empty(fallback.Received)

    match clickCallback with
    | Some cb -> cb "/Users/alice/Pictures/shot.png"
    | None -> Assert.Fail("Expected notification click callback to be registered")

    Assert.Equal<string list>([ "/Users/alice/Pictures/shot.png" ], explorer.Revealed)

[<Fact>]
let ``MacNotificationService falls back cleanly when native init or show fails`` () =
    let fallback1 = SpyNotificationService()
    let explorer = SpyFileExplorer()

    let initFailed =
        MacNotificationService(
            FakePackageInfo(PackagingKind.MacAppBundle),
            fallback1,
            explorer,
            (fun _ -> false),
            (fun _ _ _ -> failwith "Should not call show when init failed")
        )

    Assert.False(initFailed.IsNativeEnabled)
    (initFailed :> INotificationService).Show(samplePayload)
    Assert.Equal<NotificationPayload list>([ samplePayload ], fallback1.Received)

    let fallback2 = SpyNotificationService()
    let showFailed =
        MacNotificationService(
            FakePackageInfo(PackagingKind.MacAppBundle),
            fallback2,
            explorer,
            (fun _ -> true),
            (fun _ _ _ -> false)
        )

    Assert.True(showFailed.IsNativeEnabled)
    (showFailed :> INotificationService).Show(samplePayload)
    Assert.Equal<NotificationPayload list>([ samplePayload ], fallback2.Received)

[<Fact>]
let ``MacNotificationService live unpackaged instance falls back cleanly without crashing`` () =
    let fallback = SpyNotificationService()
    let explorer = SpyFileExplorer()
    let pkg = MacPackageInfo("/usr/local/bin/fshot", "")
    let svc = MacNotificationService(pkg, fallback, explorer)

    Assert.False(svc.IsNativeEnabled)
    (svc :> INotificationService).Show(samplePayload)
    Assert.Equal<NotificationPayload list>([ samplePayload ], fallback.Received)
