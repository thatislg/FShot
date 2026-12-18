namespace FShot.Platform.Win32

open FShot.Platform.Abstractions.Startup
open FShot.Platform.Win32.Startup

/// Triển khai IStartupService cho Windows (Registry Run key / MSIX StartupTask).
type Win32StartupService() =
    interface IStartupService with
        member _.IsEnabledAsync() =
            async { return StartupRegistration.isStartupEnabled() }

        member _.SetEnabledAsync(enabled) =
            async {
                match StartupRegistration.setStartup enabled with
                | Ok () -> return Ok(StartupRegistration.isStartupEnabled())
                | Error msg -> return Error(StartupError.IoError msg)
            }
