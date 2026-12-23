namespace FShot.UI.Windows

open System
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen

/// Vị trí và kích thước thẻ màn hình (đơn vị DIP) trong khung bản đồ của `ScreenPickerWindow`.
type ScreenCardLayout =
    {
      ScreenIndex: int
      Bounds: Rect
    }

/// Hướng di chuyển khung chọn bằng phím mũi tên.
type NavigationDirection =
    | Left
    | Right
    | Up
    | Down

/// Tham số bố cục sơ đồ không gian tương đối (xem thiết kế mục 6.2).
type PickerLayoutOptions =
    {
      MaxMapWidth: float
      MaxMapHeight: float
      MinCardWidth: float
      MinCardHeight: float
      Gap: float
    }

/// Kết quả bố cục bản đồ màn hình.
type PickerLayoutResult =
    {
      Cards: ScreenCardLayout list
      MapWidth: float
      MapHeight: float
    }

/// Thuật toán thuần dựng sơ đồ không gian tương đối cho `ScreenPickerWindow`.
/// Hỗ trợ tọa độ âm, màn hình xoay dọc/ngang, 2/3/4+ màn hình và điều hướng phím mũi tên.
module ScreenPickerLayout =

    let defaultOptions: PickerLayoutOptions =
        {
          MaxMapWidth = 620.0
          MaxMapHeight = 320.0
          MinCardWidth = 160.0
          MinCardHeight = 110.0
          Gap = 10.0
        }

    /// Tính hình chữ nhật bao tổng từ `VirtualBounds` của các màn hình.
    let unionBounds (screens: ScreenInfo list) : Rect =
        match screens with
        | [] -> { X = 0.0; Y = 0.0; Width = 0.0; Height = 0.0 }
        | first :: rest ->
            let minX, minY, maxX, maxY =
                rest
                |> List.fold
                    (fun (lx, ty, rx, by) s ->
                        let b = s.VirtualBounds
                        min lx b.Left, min ty b.Top, max rx b.Right, max by b.Bottom)
                    (first.VirtualBounds.Left, first.VirtualBounds.Top, first.VirtualBounds.Right, first.VirtualBounds.Bottom)
            { X = minX; Y = minY; Width = max 0.0 (maxX - minX); Height = max 0.0 (maxY - minY) }

    /// Giải quyết chồng lấn giữa các thẻ (do áp `MinCardWidth`/`MinCardHeight` hoặc thêm `Gap`),
    /// vẫn giữ nguyên vị trí tương đối giữa các màn hình.
    let private resolveOverlaps (gap: float) (cards: ScreenCardLayout[]) =
        let maxIterations = 24
        let mutable iter = 0
        let mutable moved = true

        while moved && iter < maxIterations do
            moved <- false
            iter <- iter + 1
            for i in 0 .. cards.Length - 1 do
                for j in i + 1 .. cards.Length - 1 do
                    let a = cards.[i].Bounds
                    let b = cards.[j].Bounds

                    let aCx = a.X + a.Width / 2.0
                    let aCy = a.Y + a.Height / 2.0
                    let bCx = b.X + b.Width / 2.0
                    let bCy = b.Y + b.Height / 2.0

                    let reqW = (a.Width + b.Width) / 2.0 + gap
                    let reqH = (a.Height + b.Height) / 2.0 + gap

                    let dx = bCx - aCx
                    let dy = bCy - aCy

                    let overlapX = reqW - abs dx
                    let overlapY = reqH - abs dy

                    if overlapX > 0.01 && overlapY > 0.01 then
                        moved <- true
                        if overlapX <= overlapY then
                            let sign = if dx >= 0.0 then 1.0 else -1.0
                            let shift = overlapX / 2.0 * sign
                            cards.[i] <- { cards.[i] with Bounds = { a with X = a.X - shift } }
                            cards.[j] <- { cards.[j] with Bounds = { b with X = b.X + shift } }
                        else
                            let sign = if dy >= 0.0 then 1.0 else -1.0
                            let shift = overlapY / 2.0 * sign
                            cards.[i] <- { cards.[i] with Bounds = { a with Y = a.Y - shift } }
                            cards.[j] <- { cards.[j] with Bounds = { b with Y = b.Y + shift } }

    /// Tính bố cục thẻ màn hình trong khung bản đồ kích thước `(MapWidth, MapHeight)`.
    let computeLayout (options: PickerLayoutOptions) (screens: ScreenInfo list) : PickerLayoutResult =
        match screens with
        | [] ->
            { Cards = []; MapWidth = 0.0; MapHeight = 0.0 }
        | _ ->
            let unionRect = unionBounds screens
            let scaleX = if unionRect.Width > 0.0 then options.MaxMapWidth / unionRect.Width else 1.0
            let scaleY = if unionRect.Height > 0.0 then options.MaxMapHeight / unionRect.Height else 1.0
            let kMap = min scaleX scaleY

            let rawCards =
                screens
                |> List.map (fun s ->
                    let b = s.VirtualBounds
                    let rawW = b.Width * kMap
                    let rawH = b.Height * kMap
                    let w = max options.MinCardWidth rawW
                    let h = max options.MinCardHeight rawH
                    let cx = (b.X + b.Width / 2.0 - unionRect.X) * kMap
                    let cy = (b.Y + b.Height / 2.0 - unionRect.Y) * kMap
                    {
                      ScreenIndex = s.Index
                      Bounds = { X = cx - w / 2.0; Y = cy - h / 2.0; Width = w; Height = h }
                    })
                |> List.toArray

            resolveOverlaps options.Gap rawCards

            let minX = rawCards |> Array.map (fun c -> c.Bounds.Left) |> Array.min
            let minY = rawCards |> Array.map (fun c -> c.Bounds.Top) |> Array.min

            let normalized =
                rawCards
                |> Array.map (fun c ->
                    { c with Bounds = { c.Bounds with X = c.Bounds.X - minX; Y = c.Bounds.Y - minY } })
                |> Array.toList

            let mapW = normalized |> List.map (fun c -> c.Bounds.Right) |> List.max
            let mapH = normalized |> List.map (fun c -> c.Bounds.Bottom) |> List.max

            { Cards = normalized; MapWidth = mapW; MapHeight = mapH }

    /// Tìm `ScreenIndex` của thẻ lân cận gần nhất theo hướng phím mũi tên.
    let findNeighbor (direction: NavigationDirection) (currentScreenIndex: int) (cards: ScreenCardLayout list) : int option =
        match cards |> List.tryFind (fun c -> c.ScreenIndex = currentScreenIndex) with
        | None -> None
        | Some current ->
            let cx = current.Bounds.X + current.Bounds.Width / 2.0
            let cy = current.Bounds.Y + current.Bounds.Height / 2.0
            let eps = 0.5

            let scoreFor (candidate: ScreenCardLayout) =
                if candidate.ScreenIndex = currentScreenIndex then
                    None
                else
                    let tx = candidate.Bounds.X + candidate.Bounds.Width / 2.0
                    let ty = candidate.Bounds.Y + candidate.Bounds.Height / 2.0
                    let dx = tx - cx
                    let dy = ty - cy
                    match direction with
                    | Left when dx < -eps -> Some (abs dx + abs dy * 2.5)
                    | Right when dx > eps -> Some (abs dx + abs dy * 2.5)
                    | Up when dy < -eps -> Some (abs dy + abs dx * 2.5)
                    | Down when dy > eps -> Some (abs dy + abs dx * 2.5)
                    | _ -> None

            cards
            |> List.choose (fun c -> scoreFor c |> Option.map (fun s -> c.ScreenIndex, s))
            |> List.sortBy snd
            |> List.tryHead
            |> Option.map fst

    /// Xoay vòng sang thẻ kế tiếp (dùng cho phím `Tab`).
    let nextIndex (currentScreenIndex: int) (cards: ScreenCardLayout list) : int option =
        match cards with
        | [] -> None
        | first :: _ ->
            match cards |> List.tryFindIndex (fun c -> c.ScreenIndex = currentScreenIndex) with
            | None -> Some first.ScreenIndex
            | Some i ->
                let next = (i + 1) % cards.Length
                Some cards.[next].ScreenIndex
