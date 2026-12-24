using System;
using System.IO;
using FuseOpen.Native.Images;

class Program
{
    const string OpaqueIndexedPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAMAAADD/I+4AAAABlBMVEX/AAAAAP9sof2OAAAAC0lEQVR4nGNgYAQAAAQAAr96P0oAAAAASUVORK5CYII=";
    const string TransparentIndexedPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAMAAADD/I+4AAAABlBMVEX/AAAAAP9sof2OAAAAAnRSTlMA/1uRIrUAAAALSURBVHicY2BgBAAABAACv3o/SgAAAABJRU5ErkJggg==";

    static byte PngColorType(byte[] png) => png[25];

    static (byte R, byte G, byte B, byte A) Pixel(Image image, int x, int y)
    {
        var bytes = image.ReadData();
        int channels = (int)image.PixelFormat;
        int i = (y * image.Width + x) * channels;
        return channels switch
        {
            1 => (bytes[i], bytes[i], bytes[i], 255),
            2 => (bytes[i], bytes[i], bytes[i], bytes[i + 1]),
            3 => (bytes[i], bytes[i + 1], bytes[i + 2], 255),
            4 => (bytes[i], bytes[i + 1], bytes[i + 2], bytes[i + 3]),
            _ => throw new Exception("Unexpected pixel format")
        };
    }

    static void TestProcessing(ImageBackend backend)
    {
        var filename = Path.Combine(Path.GetTempPath(),
            "FuseOpen.Native.Images." + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            using (var output = File.Create(filename))
                PngWriter.Save(output, 2, 1, PixelFormat.RGB888,
                    new byte[] { 255, 0, 0, 0, 0, 255 });
            using var rgb = new Image(filename, backend);
            if (rgb.HasAlphaChannel || !rgb.IsOpaque)
                throw new Exception(backend + " RGB source alpha metadata is wrong");
            using var enlarged = rgb.Resize(4, 1);
            using var reduced = rgb.Resize(1, 1);
            if (enlarged.Width != 4 || enlarged.Height != 1 ||
                enlarged.HasAlphaChannel || !enlarged.IsOpaque ||
                Pixel(enlarged, 0, 0).R <= Pixel(enlarged, 0, 0).B ||
                Pixel(enlarged, 3, 0).B <= Pixel(enlarged, 3, 0).R)
                throw new Exception(backend + " RGB enlargement failed");
            var average = Pixel(reduced, 0, 0);
            if (reduced.Width != 1 || reduced.Height != 1 ||
                average.R < 80 || average.R > 175 ||
                average.B < 80 || average.B > 175)
                throw new Exception(backend + " RGB reduction failed");
            using var png = new MemoryStream();
            enlarged.Save(png, ".png");
            if (PngColorType(png.ToArray()) != 2)
                throw new Exception(backend + " opaque RGB acquired a PNG alpha channel");

            using var opaquePalette = new Image("opaque-indexed.png",
                Convert.FromBase64String(OpaqueIndexedPng), backend);
            if (opaquePalette.HasAlphaChannel || !opaquePalette.IsOpaque)
                throw new Exception(backend + " opaque indexed PNG metadata is wrong");
            using var opaqueResized = opaquePalette.Resize(4, 1);
            using var opaqueOutput = new MemoryStream();
            opaqueResized.SaveAsPng(opaqueOutput);
            if (PngColorType(opaqueOutput.ToArray()) != 2)
                throw new Exception(backend + " opaque indexed PNG was not saved as RGB");

            using var transparentPalette = new Image("transparent-indexed.png",
                Convert.FromBase64String(TransparentIndexedPng), backend);
            if (!transparentPalette.HasAlphaChannel || transparentPalette.IsOpaque)
                throw new Exception(backend + " transparent indexed PNG metadata is wrong");
            using var transparentResized = transparentPalette.Resize(4, 1);
            var blended = Pixel(transparentResized, 1, 0);
            if (transparentResized.Width != 4 || transparentResized.Height != 1 ||
                !transparentResized.HasAlphaChannel || transparentResized.IsOpaque ||
                blended.A == 0 || blended.A == 255 || blended.R > 5 || blended.B < 245)
                throw new Exception(backend + " transparent bicubic resize failed");
            using var transparentOutput = new MemoryStream();
            transparentResized.Save(transparentOutput, "");
            if (PngColorType(transparentOutput.ToArray()) != 6)
                throw new Exception(backend + " transparent PNG lost its alpha channel");

            try
            {
                rgb.Resize(0, 1);
                throw new Exception("Resize accepted a zero width");
            }
            catch (ArgumentOutOfRangeException) { }
        }
        finally
        {
            File.Delete(filename);
        }
        Console.WriteLine(backend + " image processing: passed");
    }

    static void TestRawPngSave(ImageBackend backend, PixelFormat format,
                               byte[] pixels, byte[] expectedRgba)
    {
        var filename = Path.Combine(Path.GetTempPath(),
            "FuseOpen.Native.Images." + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            using (var output = File.Create(filename))
                PngWriter.Save(output, 2, 2, format, pixels);
            using (var saved = new Image(filename, backend))
            {
                var decoded = saved.ReadData();
                bool matchesSource = saved.PixelFormat == format &&
                    decoded.AsSpan().SequenceEqual(pixels);
                bool matchesRgba = saved.PixelFormat == PixelFormat.RGBA8888 &&
                    decoded.AsSpan().SequenceEqual(expectedRgba);
                if (saved.Width != 2 || saved.Height != 2 ||
                    (!matchesSource && !matchesRgba))
                    throw new Exception(backend + " " + format + " PNG saving failed");
            }
        }
        finally
        {
            File.Delete(filename);
        }
    }

    static void TestRawJpegSave(ImageBackend backend, PixelFormat format,
                                byte[] pixel, byte red, byte green, byte blue)
    {
        var pixels = new byte[pixel.Length * 4];
        for (int i = 0; i < pixels.Length; i += pixel.Length)
            pixel.CopyTo(pixels, i);
        using var output = new MemoryStream();
        JpegWriter.Save(output, 2, 2, format, pixels);
        var encoded = output.ToArray();
        if (encoded.Length < 4 || encoded[0] != 255 || encoded[1] != 216)
            throw new Exception(backend + " " + format + " raw JPEG encoding failed");
        using var image = new Image("raw.jpg", encoded, backend);
        var decoded = Pixel(image, 0, 0);
        if (image.Width != 2 || image.Height != 2 || image.HasAlphaChannel ||
            Math.Abs(decoded.R - red) > 40 ||
            Math.Abs(decoded.G - green) > 40 ||
            Math.Abs(decoded.B - blue) > 40)
            throw new Exception(backend + " " + format + " raw JPEG saving failed");
    }

    static void TestPng(string filename, ImageBackend backend)
    {
        var expected = new byte[] { 255, 0, 0, 255, 0, 0, 255, 255 };
        using (var image = new Image(filename, backend))
        {
            var pixels = image.ReadData();
            if (image.Width != 2 || image.Height != 1 ||
                !image.HasAlphaChannel || !image.IsOpaque ||
                image.PixelFormat != PixelFormat.RGBA8888 ||
                pixels.Length != 8 || pixels[0] != 255 || pixels[1] != 0 ||
                pixels[2] != 0 || pixels[3] != 255 || pixels[4] != 0 ||
                pixels[5] != 0 || pixels[6] != 255 || pixels[7] != 255)
                throw new Exception(backend + " PNG decoding failed");
        }
        using (var stream = File.OpenRead(filename))
        using (var image = new Image(filename, stream, backend))
        {
            if (image.ReadData().Length != 8)
                throw new Exception(backend + " PNG stream decoding failed");
        }
        var savedFile = Path.Combine(Path.GetTempPath(),
            "FuseOpen.Native.Images." + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            using (var image = new Image(filename, backend))
                image.SaveAsPng(savedFile);
            using (var saved = new Image(savedFile, backend))
                if (!saved.ReadData().AsSpan().SequenceEqual(expected))
                    throw new Exception(backend + " PNG saving failed");

            using (var image = new Image(filename, backend))
                image.Save(savedFile);
            using (var saved = new Image(savedFile, backend))
                if (!saved.ReadData().AsSpan().SequenceEqual(expected))
                    throw new Exception(backend + " PNG filename save failed");

            using (var output = File.Create(savedFile))
                PngWriter.Save(output, 2, 1,
                    PixelFormat.RGBA8888, expected);
            using (var saved = new Image(savedFile, backend))
                if (!saved.ReadData().AsSpan().SequenceEqual(expected))
                    throw new Exception(backend + " raw pixel PNG saving failed");
        }
        finally
        {
            File.Delete(savedFile);
        }
        var extensionlessFile = Path.Combine(Path.GetTempPath(),
            "UnoNativeImages" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var image = new Image(filename, backend))
                image.Save(extensionlessFile);
            using var saved = new Image(extensionlessFile, backend);
            if (!saved.ReadData().AsSpan().SequenceEqual(expected))
                throw new Exception(backend + " default PNG filename save failed");
        }
        finally
        {
            File.Delete(extensionlessFile);
        }
        TestRawPngSave(backend, PixelFormat.L8,
            new byte[] { 0, 85, 170, 255 },
            new byte[] { 0, 0, 0, 255, 85, 85, 85, 255,
                         170, 170, 170, 255, 255, 255, 255, 255 });
        TestRawPngSave(backend, PixelFormat.LA88,
            new byte[] { 0, 0, 85, 255, 170, 255, 255, 255 },
            new byte[] { 0, 0, 0, 0, 85, 85, 85, 255,
                         170, 170, 170, 255, 255, 255, 255, 255 });
        TestRawPngSave(backend, PixelFormat.RGB888,
            new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255 },
            new byte[] { 255, 0, 0, 255, 0, 255, 0, 255,
                         0, 0, 255, 255, 255, 255, 255, 255 });
        var rgba = new byte[] { 255, 0, 0, 255, 0, 255, 0, 255,
                                0, 0, 255, 255, 0, 0, 0, 0 };
        TestRawPngSave(backend, PixelFormat.RGBA8888,
            rgba, rgba);
        Console.WriteLine(backend + " PNG decode/save: passed");
    }

    static void TestJpeg(string filename, ImageBackend backend)
    {
        TestRawJpegSave(backend, PixelFormat.L8,
            new byte[] { 180 }, 180, 180, 180);
        TestRawJpegSave(backend, PixelFormat.LA88,
            new byte[] { 180, 0 }, 180, 180, 180);
        TestRawJpegSave(backend, PixelFormat.RGB888,
            new byte[] { 255, 0, 0 }, 255, 0, 0);
        TestRawJpegSave(backend, PixelFormat.RGBA8888,
            new byte[] { 255, 0, 0, 0 }, 255, 0, 0);
        using (var image = new Image(filename, backend))
        {
            var size = image.ReadData().Length;
            if (image.Width != 2 || image.Height != 1 ||
                image.HasAlphaChannel || !image.IsOpaque ||
                (size != 6 && size != 8))
                throw new Exception(backend + " JPEG decoding failed");

            using var output = new MemoryStream();
            image.Save(output, ".jpg");
            var encoded = output.ToArray();
            if (encoded.Length < 4 || encoded[0] != 255 || encoded[1] != 216 ||
                encoded[^2] != 255 || encoded[^1] != 217)
                throw new Exception(backend + " JPEG encoding failed");
            using var decoded = new Image("encoded.jpg", encoded, backend);
            if (decoded.Width != 2 || decoded.Height != 1 ||
                decoded.HasAlphaChannel || !decoded.IsOpaque)
                throw new Exception(backend + " JPEG output could not be decoded");
        }
        using (var stream = File.OpenRead(filename))
        using (var image = new Image(filename, stream, backend))
        {
            var size = image.ReadData().Length;
            if (size != 6 && size != 8)
                throw new Exception(backend + " JPEG stream decoding failed");
        }
        var savedFile = Path.Combine(Path.GetTempPath(),
            "FuseOpen.Native.Images." + Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            using (var image = new Image(filename, backend))
                image.SaveAsJpeg(savedFile);
            using (var saved = new Image(savedFile, backend))
            {
                int size = saved.ReadData().Length;
                if (saved.Width != 2 || saved.Height != 1 ||
                    (size != 6 && size != 8))
                    throw new Exception(backend + " JPEG filename save failed");
            }

            using (var image = new Image(filename, backend))
                image.Save(savedFile);
            using (var saved = new Image(savedFile, backend))
            {
                int size = saved.ReadData().Length;
                if (saved.Width != 2 || saved.Height != 1 ||
                    (size != 6 && size != 8))
                    throw new Exception(backend + " JPEG saving failed");
            }
        }
        finally
        {
            File.Delete(savedFile);
        }
        Console.WriteLine(backend + " JPEG decode/save: passed");
    }

    static int Main(string[] args)
    {
        if (args.Length > 1)
        {
            Console.Error.WriteLine("Usage: FuseOpen.Native.Images.Tests [native-library-dir]");
            return 2;
        }
        if (args.Length == 1)
            NativeLib.Initialize(args[0]);

        var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        bool ran = false;
        foreach (var backend in new[] {
            ImageBackend.ImageIO, ImageBackend.LibPng, ImageBackend.Stb, ImageBackend.Wic })
        {
            if (Image.IsBackendAvailable(backend))
            {
                TestPng(Path.Combine(assets, "red-blue.png"), backend);
                TestProcessing(backend);
                ran = true;
            }
            else
                Console.WriteLine(backend + " PNG: unavailable");
        }
        foreach (var backend in new[] {
            ImageBackend.ImageIO, ImageBackend.LibJpegTurbo, ImageBackend.Stb, ImageBackend.Wic })
        {
            if (Image.IsBackendAvailable(backend))
            {
                TestJpeg(Path.Combine(assets, "red-blue.jpg"), backend);
                ran = true;
            }
            else
                Console.WriteLine(backend + " JPEG: unavailable");
        }
        if (!ran)
            throw new Exception("No image backend was available");
        return 0;
    }
}
