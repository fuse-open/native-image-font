using System;
using System.IO;
using FuseOpen.Native.Fonts;

class Program
{
    static void TestFont(string fontFile, FontBackend backend)
    {
        using (var font = new FontFace(fontFile, backend))
        {
            if (string.IsNullOrEmpty(font.FamilyName) || !font.ContainsGlyph(32, 'A'))
                throw new Exception(backend + " font name or glyph lookup failed");
            if (font.GetAscender(32) <= 0 || font.GetLineHeight(32) <= 0)
                throw new Exception(backend + " font metrics failed");
            var glyph = font.RenderGlyph(32, 'A', FontRenderMode.Normal);
            bool hasInk = Array.Exists(glyph.Bitmap, pixel => pixel != 0);
            if (glyph.Bitmap.Length == 0 || !hasInk)
                throw new Exception(backend + " glyph rendering failed: " +
                    glyph.Width + "x" + glyph.Height + ", " + glyph.Bitmap.Length +
                    " bytes, ink " + hasInk);
            font.TryGetKerning(32, 'A', 'V', out float kerningX, out float kerningY);
            if (!float.IsFinite(kerningX) || !float.IsFinite(kerningY))
                throw new Exception(backend + " kerning failed");
            Console.WriteLine(backend + " " + font.FamilyName + " / " + font.StyleName +
                              ": " + glyph.Width + "x" + glyph.Height);
        }

        using (var stream = File.OpenRead(fontFile))
        using (var font = new FontFace(stream, backend))
        {
            if (!font.ContainsGlyph(32, 'A'))
                throw new Exception(backend + " font stream loading failed");
        }
    }

    static int Main(string[] args)
    {
        if (args.Length > 2)
        {
            Console.Error.WriteLine("Usage: FuseOpen.Native.Fonts.Tests [native-library-dir] [font-file]");
            return 2;
        }

        var fontFile = args.Length == 2 ? args[1] :
            Path.Combine(AppContext.BaseDirectory, "Assets", "UnoTest.ttf");
        if (args.Length >= 1)
            NativeLib.Initialize(args[0]);

        bool ran = false;
        foreach (var backend in new[] {
            FontBackend.CoreText, FontBackend.DirectWrite, FontBackend.FreeType, FontBackend.Stb })
        {
            if (FontFace.IsBackendAvailable(backend))
            {
                TestFont(fontFile, backend);
                ran = true;
            }
            else
                Console.WriteLine(backend + ": unavailable");
        }
        if (!ran)
            throw new Exception("No font backend was available");
        return 0;
    }
}
