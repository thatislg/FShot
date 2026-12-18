namespace FShot.Rendering.Skia.Renderers

open System
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Rendering.Skia.Converters
open SkiaSharp

/// Vẽ các annotation lên Skia canvas.
/// Xem tài liệu 09_04_AnnotationRenderer.md.
/// Đã triển khai: Pencil, Line, Arrow, Rectangle, Circle.
/// Marker, Text, Pixelate còn lại cho P1.17–P1.19.
module AnnotationRenderer =

    /// Kiểm tra ký tự thuộc phạm vi CJK (Nhật/Trung/Hàn).
    let private isCjk (c: char) =
        let code = int c
        (code >= 0x2E80 && code <= 0x9FFF)
        || (code >= 0x3000 && code <= 0x30FF) // Hiragana/Katakana
        || (code >= 0xF900 && code <= 0xFAFF) // CJK Compatibility Ideographs
        || (code >= 0xFF00 && code <= 0xFFEF) // Fullwidth forms

    /// Tạo SKFont với fallback CJK: nếu text chứa ký tự CJK, dùng SKFontManager.MatchCharacter
    /// để tìm font hỗ trợ (Noto Sans CJK / DejaVu) thay vì hiển thị ô vuông □ trên Linux.
    let private createFont (fontName: string option) (text: string) (fontSize: float32) : SKFont =
        let baseTypeface =
            match fontName with
            | Some name -> SKTypeface.FromFamilyName(name)
            | None -> SKTypeface.Default
        let typeface =
            match text |> Seq.tryFind isCjk with
            | Some c ->
                let t = SKFontManager.Default.MatchCharacter(c)
                if isNull t then baseTypeface else t
            | None -> baseTypeface
        new SKFont(typeface, fontSize)

    /// Vẽ một Annotation lên canvas tại tọa độ vật lý.
    /// Hiện tại triển khai đầy đủ cho Pencil; các tool khác được bỏ qua
    /// và sẽ bổ sung trong các task P1.13–P1.19 tiếp theo.
    let renderAnnotation (canvas: SKCanvas) (scale: ScaleFactor) (annotation: Annotation) : unit =
        match annotation.Tool with
        | Tool.Pencil points ->
            if List.isEmpty points then
                ()
            else
                let segments = PathSmoothing.toSmoothedSegments annotation.Style.StrokeWidth points

                if List.isEmpty segments then
                    ()
                else
                    use pathBuilder = new SKPathBuilder()
                    let (start, ctrl, target) = List.head segments
                    pathBuilder.MoveTo(DomainToSkia.pointToSkPhysical scale start)
                    pathBuilder.QuadTo(
                        DomainToSkia.pointToSkPhysical scale ctrl,
                        DomainToSkia.pointToSkPhysical scale target
                    )

                    for (_, c, e) in List.tail segments do
                        pathBuilder.QuadTo(
                            DomainToSkia.pointToSkPhysical scale c,
                            DomainToSkia.pointToSkPhysical scale e
                        )

                    use path = pathBuilder.Detach()
                    let strokeWidth =
                        DomainToSkia.strokeWidthToSkPhysical scale annotation.Style.StrokeWidth

                    use paint = DomainToSkia.createStrokePaint annotation.Style.Color strokeWidth
                    canvas.DrawPath(path, paint)

        | Tool.Line (startPoint, endPoint) ->
            let a = DomainToSkia.pointToSkPhysical scale startPoint
            let b = DomainToSkia.pointToSkPhysical scale endPoint
            let strokeWidth =
                DomainToSkia.strokeWidthToSkPhysical scale annotation.Style.StrokeWidth
            use paint = DomainToSkia.createStrokePaint annotation.Style.Color strokeWidth
            canvas.DrawLine(a, b, paint)

        | Tool.Arrow (startPoint, endPoint, _) ->
            let a = DomainToSkia.pointToSkPhysical scale startPoint
            let b = DomainToSkia.pointToSkPhysical scale endPoint
            let strokeWidth =
                DomainToSkia.strokeWidthToSkPhysical scale annotation.Style.StrokeWidth
            use paint = DomainToSkia.createStrokePaint annotation.Style.Color strokeWidth
            canvas.DrawLine(a, b, paint)

            // Chóp mũi tên tam giác nằm ở đầu đích B.
            // Góc giữa mỗi cạnh chóp và trục chính là 30° (π/6); chiều dài chóp = 4 × stroke width.
            // Nếu start/end trùng nhau (len ≈ 0) thì bỏ qua để tránh chia cho 0.
            let dx = float (b.X - a.X)
            let dy = float (b.Y - a.Y)
            let len = Math.Sqrt(dx * dx + dy * dy)
            if len > 1e-6 then
                let ux = dx / len
                let uy = dy / len
                let arrowLength = float strokeWidth * 4.0
                let theta = Math.PI / 6.0
                let cosTheta = Math.Cos(theta)
                let sinTheta = Math.Sin(theta)

                let p1x = float b.X - arrowLength * (ux * cosTheta - uy * sinTheta)
                let p1y = float b.Y - arrowLength * (ux * sinTheta + uy * cosTheta)
                let p2x = float b.X - arrowLength * (ux * cosTheta + uy * sinTheta)
                let p2y = float b.Y - arrowLength * (-ux * sinTheta + uy * cosTheta)

                canvas.DrawLine(b, SKPoint(float32 p1x, float32 p1y), paint)
                canvas.DrawLine(b, SKPoint(float32 p2x, float32 p2y), paint)

        | Tool.Rectangle (startPoint, endPoint, cornerRadius) ->
            // Luôn vẽ từ góc trên-trái vì start/end có thể ở bất kỳ hướng kéo nào.
            let x = Math.Min(startPoint.X, endPoint.X) * scale.Value
            let y = Math.Min(startPoint.Y, endPoint.Y) * scale.Value
            let w = Math.Abs(endPoint.X - startPoint.X) * scale.Value
            let h = Math.Abs(endPoint.Y - startPoint.Y) * scale.Value
            let rect = SKRect(float32 x, float32 y, float32 (x + w), float32 (y + h))
            // Giới hạn bán kính bo góc không vượt quá nửa cạnh ngắn hơn để tránh lỗi hình học.
            let r = Math.Min(cornerRadius * scale.Value, Math.Min(w / 2.0, h / 2.0)) |> float32
            let strokeWidth = DomainToSkia.strokeWidthToSkPhysical scale annotation.Style.StrokeWidth
            use paint = DomainToSkia.createStrokePaint annotation.Style.Color strokeWidth
            canvas.DrawRoundRect(rect, r, r, paint)

        | Tool.Circle (startPoint, endPoint, aspectLocked) ->
            // Tương tự Rectangle: normalize về góc trên-trái.
            let x = Math.Min(startPoint.X, endPoint.X)
            let y = Math.Min(startPoint.Y, endPoint.Y)
            let w = Math.Abs(endPoint.X - startPoint.X)
            let h = Math.Abs(endPoint.Y - startPoint.Y)
            // Khi aspectLocked (Ctrl), dùng cạnh ngắn hơn cho cả width và height → hình tròn.
            let side = Math.Min(w, h)
            let rect =
                if aspectLocked then
                    SKRect(
                        float32 (x * scale.Value),
                        float32 (y * scale.Value),
                        float32 ((x + side) * scale.Value),
                        float32 ((y + side) * scale.Value)
                    )
                else
                    SKRect(
                        float32 (x * scale.Value),
                        float32 (y * scale.Value),
                        float32 ((x + w) * scale.Value),
                        float32 ((y + h) * scale.Value)
                    )
            let strokeWidth = DomainToSkia.strokeWidthToSkPhysical scale annotation.Style.StrokeWidth
            use paint = DomainToSkia.createStrokePaint annotation.Style.Color strokeWidth
            canvas.DrawOval(rect, paint)

        | Tool.Marker points ->
            // Marker vẽ nét bán trong suốt phủ lên ảnh gốc.
            // MVP: alpha = 0.35, độ dày gấp 3 lần StrokeWidth hiện tại.
            if List.isEmpty points then
                ()
            else
                let strokeWidth =
                    DomainToSkia.strokeWidthToSkPhysical scale annotation.Style.StrokeWidth * 3.0f

                use paint = DomainToSkia.createStrokePaint annotation.Style.Color strokeWidth
                paint.Color <-
                    let c = DomainToSkia.colorToSk annotation.Style.Color
                    // Giữ 35% alpha so với alpha gốc; nếu màu gốc alpha < 255 thì tỉ lệ cũng giảm theo.
                    SKColor(c.Red, c.Green, c.Blue, byte (float c.Alpha * 0.35))

                use pathBuilder = new SKPathBuilder()
                let start = DomainToSkia.pointToSkPhysical scale (List.head points)
                pathBuilder.MoveTo(start)

                for p in List.tail points do
                    pathBuilder.LineTo(DomainToSkia.pointToSkPhysical scale p)

                use path = pathBuilder.Detach()
                canvas.DrawPath(path, paint)

        | Tool.Text (position, content, alignment) when not (String.IsNullOrWhiteSpace content) ->
            let text = content.Trim()
            let fontSize = float32 annotation.Style.FontSize * float32 scale.Value
            if fontSize > 0.0f then
                use font = createFont annotation.Style.FontName text fontSize

                use paint = new SKPaint()
                paint.IsAntialias <- true
                paint.Color <- DomainToSkia.colorToSk annotation.Style.Color

                let baseline = DomainToSkia.pointToSkPhysical scale position
                let textAlign =
                    match alignment with
                    | TextAlignment.Left -> SKTextAlign.Left
                    | TextAlignment.Center -> SKTextAlign.Center
                    | TextAlignment.Right -> SKTextAlign.Right

                // Hỗ trợ văn bản nhiều dòng (FR-ANN-21): tách theo ký tự xuống dòng,
                // mỗi dòng được vẽ ở baseline dịch xuống theo lineHeight = 1.2 × fontSize.
                let lineHeight = fontSize * 1.2f
                text.Split('\n')
                |> Array.iteri (fun i line ->
                    let y = float32 baseline.Y + float32 i * lineHeight
                    canvas.DrawText(line, float32 baseline.X, y, textAlign, font, paint))

        | Tool.Pixelate (startPoint, endPoint, blockSize) ->
            // Pixelate tái tạo từ ảnh gốc trong CaptureResult.
            // MVP: blockSize mặc định 10, tính trung bình pixel trong mỗi ô.
            if blockSize <= 0 then
                ()
            else
                let x0 = int (Math.Min(startPoint.X, endPoint.X))
                let y0 = int (Math.Min(startPoint.Y, endPoint.Y))
                let x1 = int (Math.Max(startPoint.X, endPoint.X))
                let y1 = int (Math.Max(startPoint.Y, endPoint.Y))
                if x1 > x0 && y1 > y0 then
                    // MVP tạm thời: vẽ hình chữ nhật mờ bán trong suốt để chỉ vùng Pixelate.
                    // Lý do: renderer này không có truy cập trực tiếp đến backing bitmap của output;
                    // xử lý pixel thật cần snapshot ảnh gốc, sẽ làm trong export pipeline.
                    // TODO: thay bằng xử lý mosaic trên raw byte khi tích hợp export.
                    use overlayPaint = new SKPaint()
                    overlayPaint.Color <- SKColor(0uy, 0uy, 0uy, 128uy)
                    overlayPaint.Style <- SKPaintStyle.Fill
                    let rect =
                        SKRect(
                            float32 x0 * float32 scale.Value,
                            float32 y0 * float32 scale.Value,
                            float32 x1 * float32 scale.Value,
                            float32 y1 * float32 scale.Value
                        )
                    canvas.DrawRect(rect, overlayPaint)

        | Tool.Icon (position, width, height, iconId) ->
            // MVP placeholder: vẽ hình chữ nhật nét đứt với chữ "ICON" bên trong.
            // Vị trí gốc là góc trên-trái của placeholder.
            let x = float32 (position.X * scale.Value)
            let y = float32 (position.Y * scale.Value)
            let w = float32 (width * scale.Value)
            let h = float32 (height * scale.Value)
            let rect = SKRect(x, y, x + w, y + h)
            let c = DomainToSkia.colorToSk annotation.Style.Color

            use strokePaint = new SKPaint()
            strokePaint.Color <- c
            strokePaint.IsStroke <- true
            strokePaint.StrokeWidth <- 2.0f
            strokePaint.PathEffect <- SKPathEffect.CreateDash([| 10.0f; 5.0f |], 0.0f)
            canvas.DrawRect(rect, strokePaint)

            use textPaint = new SKPaint()
            textPaint.Color <- c
            textPaint.IsAntialias <- true
            let fontSize = Math.Min(w / 4.0f, h / 4.0f)
            if fontSize > 4.0f then
                use font = new SKFont(SKTypeface.Default, fontSize)
                let text = if String.IsNullOrWhiteSpace iconId then "ICON" else iconId
                let textAlign = SKTextAlign.Center
                let textX = x + w / 2.0f
                let textY = y + h / 2.0f + fontSize / 3.0f
                canvas.DrawText(text, textX, textY, textAlign, font, textPaint)

        | Tool.Invert (startPoint, endPoint) ->
            // Đảo bit màu sắc trực tiếp bằng SKBlendMode.Difference trên GPU shader (FR-ANN-09).
            // Vẽ hình chữ nhật màu trắng #FFFFFFFF với chế độ Difference: |255 - dst| = 255 - dst.
            let x = Math.Min(startPoint.X, endPoint.X) * scale.Value
            let y = Math.Min(startPoint.Y, endPoint.Y) * scale.Value
            let w = Math.Abs(endPoint.X - startPoint.X) * scale.Value
            let h = Math.Abs(endPoint.Y - startPoint.Y) * scale.Value
            let rect = SKRect(float32 x, float32 y, float32 (x + w), float32 (y + h))
            use paint = new SKPaint()
            paint.Color <- SKColors.White
            paint.BlendMode <- SKBlendMode.Difference
            paint.Style <- SKPaintStyle.Fill
            canvas.DrawRect(rect, paint)

        | Tool.CircleCounter (center, index, radius) ->
            // Huy hiệu số: nền tròn tô màu vẽ, chữ số tương phản theo luminance (FR-ANN-10).
            let cx = float32 (center.X * scale.Value)
            let cy = float32 (center.Y * scale.Value)
            let r = float32 (radius * scale.Value)

            use fillPaint = new SKPaint()
            fillPaint.Style <- SKPaintStyle.Fill
            fillPaint.IsAntialias <- true
            fillPaint.Color <- DomainToSkia.colorToSk annotation.Style.Color
            canvas.DrawCircle(cx, cy, r, fillPaint)

            use borderPaint = new SKPaint()
            borderPaint.Style <- SKPaintStyle.Stroke
            borderPaint.StrokeWidth <- 1.5f
            borderPaint.IsAntialias <- true
            borderPaint.Color <- SKColor(0x60uy, 0xFFuy, 0xFFuy, 0xFFuy)
            canvas.DrawCircle(cx, cy, r, borderPaint)

            let lightText = annotation.Style.Color.Luminance() * 255.0 > 150.0
            let textColor =
                if lightText then SKColor(0x1Euy, 0x29uy, 0x3Buy)
                else SKColors.White

            let fontSize = float32 (radius * 1.1 * scale.Value)
            use font = new SKFont(SKTypeface.Default, fontSize)
            use textPaint = new SKPaint()
            textPaint.IsAntialias <- true
            textPaint.Color <- textColor

            let text = string index
            let metrics = font.Metrics
            let baselineY = cy - (metrics.Ascent + metrics.Descent) / 2.0f
            canvas.DrawText(text, cx, baselineY, SKTextAlign.Center, font, textPaint)

        | _ ->
            // Các tool khác sẽ được triển khai sau.
            ()
