module FShot.Platform.Linux.Tests.AssemblyInfo

open Xunit

// Các test trong assembly này ghi biến môi trường toàn cục (XDG_CONFIG_HOME,
// APPIMAGE, APPDIR, FLATPAK_ID) qua Environment.SetEnvironmentVariable. xunit
// mặc định chạy các test collection song song, gây race và test thất bại ngắt
// quãng (vd. LinuxStartupTests vs SessionDetectorTests cùng đụng APPIMAGE).
// Tắt song song hóa để mọi collection chạy tuần tự.
[<assembly: CollectionBehavior(DisableTestParallelization = true)>]
do ()
