namespace FShot.Platform.MacOS.Tests

open Xunit
open FShot.Platform.MacOS.Capture

module MacColorSpaceConverterTests =

    let private bgra (r: byte) (g: byte) (b: byte) (a: byte) : byte[] = [| b; g; r; a |]

    [<Fact>]
    let ``sRGB pure primary colors remain exact with alpha 0xFF`` () =
        // 5 pixels: Red, Green, Blue, White, Black in BGRA8888
        let src =
            Array.concat
                [
                  bgra 255uy 0uy 0uy 255uy
                  bgra 0uy 255uy 0uy 255uy
                  bgra 0uy 0uy 255uy 255uy
                  bgra 255uy 255uy 255uy 255uy
                  bgra 0uy 0uy 0uy 255uy
                ]

        match MacColorSpaceConverter.convertToSrgbBgra src 5 1 20 MacColorSpace.SRgb with
        | Error err -> Assert.Fail(err)
        | Ok img ->
            Assert.Equal(5, img.Width)
            Assert.Equal(1, img.Height)
            Assert.Equal(20, img.Stride)
            Assert.Equal<byte[]>(src, img.Pixels)

    [<Fact>]
    let ``Display P3 in-gamut color is color-matched to sRGB and preserves alpha`` () =
        // Display P3 (R=200, G=100, B=50, A=255) has a different sRGB triplet after color matching.
        let src = bgra 200uy 100uy 50uy 255uy

        match MacColorSpaceConverter.convertToSrgbBgra src 1 1 4 MacColorSpace.DisplayP3 with
        | Error err -> Assert.Fail(err)
        | Ok img ->
            let b, g, r, a = img.Pixels.[0], img.Pixels.[1], img.Pixels.[2], img.Pixels.[3]
            Assert.Equal(255uy, a)
            // Display P3 red/orange is more saturated than sRGB, so R increases and G/B shift when mapped to sRGB.
            Assert.True(r > g && g > b, sprintf "Expected warm color order R>G>B, got (%d,%d,%d)" r g b)
            Assert.NotEqual<byte[]>(src, img.Pixels)

    [<Fact>]
    let ``invalid dimensions or buffer size return Error without throwing`` () =
        let buf = [| 0uy; 0uy; 0uy; 255uy |]
        Assert.True(Result.isError (MacColorSpaceConverter.convertToSrgbBgra buf 0 1 4 MacColorSpace.SRgb))
        Assert.True(Result.isError (MacColorSpaceConverter.convertToSrgbBgra buf 1 0 4 MacColorSpace.SRgb))
        Assert.True(Result.isError (MacColorSpaceConverter.convertToSrgbBgra buf 2 1 4 MacColorSpace.SRgb))
        Assert.True(Result.isError (MacColorSpaceConverter.convertToSrgbBgra buf 1 2 4 MacColorSpace.SRgb))
