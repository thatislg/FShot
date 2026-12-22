module FShot.Platform.MacOS.Tests.AssemblyInfo

open Xunit

// Tắt song song hóa các test collection để tránh race condition khi các test
// tương lai (Sub-Phase 2/3) đọc/ghi biến môi trường toàn cục (theo bài học PL3.05).
[<assembly: CollectionBehavior(DisableTestParallelization = true)>]
do ()
