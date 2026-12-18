namespace FShot.Platform.Win32

open System
open FShot.Platform.Abstractions.Lifecycle
open FShot.Platform.Win32.Lifecycle

/// Triển khai ISingleInstanceService cho Windows (Named Mutex + Named Pipe IPC).
type Win32SingleInstanceService() =
    interface ISingleInstanceService with
        member _.Enforce(args, allowMultiple, cancellationToken, onCommandReceived) =
            let onCommand (cmdArgs: string[]) = onCommandReceived (IpcMessage.Create cmdArgs)

            match SingleInstance.enforce args allowMultiple cancellationToken onCommand with
            | SingleInstanceCheckResult.FirstInstance mutex ->
                SingleInstanceResult.FirstInstance(mutex :> IDisposable)
            | SingleInstanceCheckResult.SecondaryInstance ->
                SingleInstanceResult.SecondaryInstanceForwarded
            | SingleInstanceCheckResult.MultipleAllowed ->
                SingleInstanceResult.MultipleAllowed
