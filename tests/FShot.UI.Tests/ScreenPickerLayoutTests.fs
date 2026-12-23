module FShot.UI.Tests.ScreenPickerLayoutTests

open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.UI.Windows
open Xunit

let private mkScreen (index: int) (x: float) (y: float) (w: float) (h: float) (scale: float) (isPrimary: bool) : ScreenInfo =
    let vb = { X = x; Y = y; Width = w; Height = h }
    {
      Index = index
      Name = sprintf "Display %d" index
      IsPrimary = isPrimary
      VirtualBounds = vb
      PhysicalBounds = ScreenInfo.ComputePhysicalBounds vb (ScaleFactor.Create scale)
      ScaleFactor = ScaleFactor.Create scale
    }

let private assertNoOverlap (gap: float) (cards: ScreenCardLayout list) =
    for i in 0 .. cards.Length - 1 do
        for j in i + 1 .. cards.Length - 1 do
            let a = cards.[i].Bounds
            let b = cards.[j].Bounds
            let separated =
                a.Right + gap - 0.1 <= b.Left
                || b.Right + gap - 0.1 <= a.Left
                || a.Bottom + gap - 0.1 <= b.Top
                || b.Bottom + gap - 0.1 <= a.Top
            Assert.True(
                separated,
                sprintf "Thẻ %d (%A) và thẻ %d (%A) bị chồng lấn hoặc thiếu gap %.1f" cards.[i].ScreenIndex a cards.[j].ScreenIndex b gap
            )

[<Fact>]
let ``computeLayout 2 màn hình ngang giữ đúng thứ tự trái-phải và không chồng lấn`` () =
    let s0 = mkScreen 0 0.0 0.0 1512.0 982.0 2.0 true
    let s1 = mkScreen 1 1512.0 0.0 2560.0 1440.0 1.25 false
    let res = ScreenPickerLayout.computeLayout ScreenPickerLayout.defaultOptions [ s0; s1 ]

    Assert.Equal(2, res.Cards.Length)
    let c0 = res.Cards |> List.find (fun c -> c.ScreenIndex = 0)
    let c1 = res.Cards |> List.find (fun c -> c.ScreenIndex = 1)
    Assert.True(c0.Bounds.Left < c1.Bounds.Left)
    Assert.True(c0.Bounds.Width >= ScreenPickerLayout.defaultOptions.MinCardWidth)
    Assert.True(c1.Bounds.Height >= ScreenPickerLayout.defaultOptions.MinCardHeight)
    assertNoOverlap ScreenPickerLayout.defaultOptions.Gap res.Cards

    Assert.Equal(Some 1, ScreenPickerLayout.findNeighbor Right 0 res.Cards)
    Assert.Equal(Some 0, ScreenPickerLayout.findNeighbor Left 1 res.Cards)
    Assert.Equal(None, ScreenPickerLayout.findNeighbor Left 0 res.Cards)

[<Fact>]
let ``computeLayout 3 màn hình chữ L với tọa độ âm giữ đúng quan hệ không gian`` () =
    // s0 ở giữa, s1 bên trái (X âm), s2 phía trên (Y âm)
    let s0 = mkScreen 0 0.0 0.0 1920.0 1080.0 1.0 true
    let s1 = mkScreen 1 -1920.0 0.0 1920.0 1080.0 1.0 false
    let s2 = mkScreen 2 0.0 -1080.0 1920.0 1080.0 2.0 false
    let res = ScreenPickerLayout.computeLayout ScreenPickerLayout.defaultOptions [ s0; s1; s2 ]

    Assert.Equal(3, res.Cards.Length)
    assertNoOverlap ScreenPickerLayout.defaultOptions.Gap res.Cards
    Assert.Equal(Some 1, ScreenPickerLayout.findNeighbor Left 0 res.Cards)
    Assert.Equal(Some 0, ScreenPickerLayout.findNeighbor Right 1 res.Cards)
    Assert.Equal(Some 2, ScreenPickerLayout.findNeighbor Up 0 res.Cards)
    Assert.Equal(Some 0, ScreenPickerLayout.findNeighbor Down 2 res.Cards)

[<Fact>]
let ``computeLayout màn hình dọc và ngang giữ tỉ lệ dọc-ngang và kích thước tối thiểu`` () =
    let landscape = mkScreen 0 0.0 0.0 1920.0 1080.0 1.0 true
    let portrait = mkScreen 1 1920.0 -300.0 1080.0 1920.0 1.0 false
    let res = ScreenPickerLayout.computeLayout ScreenPickerLayout.defaultOptions [ landscape; portrait ]

    let cLand = res.Cards |> List.find (fun c -> c.ScreenIndex = 0)
    let cPort = res.Cards |> List.find (fun c -> c.ScreenIndex = 1)
    Assert.True(cLand.Bounds.Width > cLand.Bounds.Height)
    Assert.True(cPort.Bounds.Height > cPort.Bounds.Width)
    assertNoOverlap ScreenPickerLayout.defaultOptions.Gap res.Cards

[<Fact>]
let ``nextIndex xoay vòng đúng cho Tab`` () =
    let s0 = mkScreen 0 0.0 0.0 1920.0 1080.0 1.0 true
    let s1 = mkScreen 1 1920.0 0.0 1920.0 1080.0 1.0 false
    let s2 = mkScreen 2 3840.0 0.0 1920.0 1080.0 1.0 false
    let res = ScreenPickerLayout.computeLayout ScreenPickerLayout.defaultOptions [ s0; s1; s2 ]

    Assert.Equal(Some 1, ScreenPickerLayout.nextIndex 0 res.Cards)
    Assert.Equal(Some 2, ScreenPickerLayout.nextIndex 1 res.Cards)
    Assert.Equal(Some 0, ScreenPickerLayout.nextIndex 2 res.Cards)
