using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace FuseOpen.Native.Fonts
{
    internal sealed class CoreTextFont : IDisposable
    {
        const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        const string CoreText = "/System/Library/Frameworks/CoreText.framework/CoreText";

        [StructLayout(LayoutKind.Sequential)]
        struct CGPoint { public double X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct CGSize { public double Width, Height; }

        [StructLayout(LayoutKind.Sequential)]
        struct CGRect { public CGPoint Origin; public CGSize Size; }

        [DllImport(CoreFoundation)]
        static extern IntPtr CFDataCreate(IntPtr allocator, IntPtr bytes, nint length);

        [DllImport(CoreFoundation)]
        static extern void CFRelease(IntPtr value);

        [DllImport(CoreFoundation)]
        static extern nint CFStringGetLength(IntPtr value);

        [DllImport(CoreFoundation)]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool CFStringGetCString(IntPtr value, byte[] buffer, nint length,
            uint encoding);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFStringCreateWithCharacters(IntPtr allocator,
            ushort[] characters, nint length);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFNumberCreate(IntPtr allocator, int numberType, ref int value);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFDictionaryCreate(IntPtr allocator, IntPtr[] keys,
            IntPtr[] values, nint count, IntPtr keyCallbacks, IntPtr valueCallbacks);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFAttributedStringCreate(IntPtr allocator, IntPtr text,
            IntPtr attributes);

        [DllImport(CoreGraphics)]
        static extern IntPtr CGDataProviderCreateWithCFData(IntPtr data);

        [DllImport(CoreGraphics)]
        static extern void CGDataProviderRelease(IntPtr provider);

        [DllImport(CoreGraphics)]
        static extern IntPtr CGFontCreateWithDataProvider(IntPtr provider);

        [DllImport(CoreGraphics)]
        static extern void CGFontRelease(IntPtr font);

        [DllImport(CoreGraphics)]
        static extern IntPtr CGColorSpaceCreateDeviceGray();

        [DllImport(CoreGraphics)]
        static extern void CGColorSpaceRelease(IntPtr colorSpace);

        [DllImport(CoreGraphics)]
        static extern IntPtr CGBitmapContextCreate(IntPtr data, nuint width, nuint height,
            nuint bitsPerComponent, nuint bytesPerRow, IntPtr colorSpace, uint bitmapInfo);

        [DllImport(CoreGraphics)]
        static extern void CGContextRelease(IntPtr context);

        [DllImport(CoreGraphics)]
        static extern void CGContextSetGrayFillColor(IntPtr context, double gray, double alpha);

        [DllImport(CoreGraphics)]
        static extern void CGContextSetShouldAntialias(IntPtr context, byte shouldAntialias);

        [DllImport(CoreText)]
        static extern IntPtr CTFontCreateWithGraphicsFont(IntPtr graphicsFont,
            double size, IntPtr matrix, IntPtr attributes);

        [DllImport(CoreText)]
        static extern IntPtr CTFontCopyFamilyName(IntPtr font);

        [DllImport(CoreText)]
        static extern IntPtr CTFontCopyName(IntPtr font, IntPtr nameKey);

        [DllImport(CoreText)]
        static extern double CTFontGetAscent(IntPtr font);

        [DllImport(CoreText)]
        static extern double CTFontGetDescent(IntPtr font);

        [DllImport(CoreText)]
        static extern double CTFontGetLeading(IntPtr font);

        [DllImport(CoreText)]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool CTFontGetGlyphsForCharacters(IntPtr font,
            ref ushort character, out ushort glyph, nint count);

        [DllImport(CoreText)]
        static extern double CTFontGetAdvancesForGlyphs(IntPtr font, int orientation,
            ref ushort glyph, out CGSize advance, nint count);

        [DllImport(CoreText)]
        static extern CGRect CTFontGetBoundingRectsForGlyphs(IntPtr font, int orientation,
            ref ushort glyph, out CGRect bounds, nint count);

        [DllImport(CoreText)]
        static extern void CTFontDrawGlyphs(IntPtr font, ref ushort glyph,
            ref CGPoint position, nint count, IntPtr context);

        [DllImport(CoreText)]
        static extern IntPtr CTLineCreateWithAttributedString(IntPtr attributedString);

        [DllImport(CoreText)]
        static extern double CTLineGetTypographicBounds(IntPtr line, IntPtr ascent,
            IntPtr descent, IntPtr leading);

        static readonly IntPtr CoreTextLibrary = OperatingSystem.IsMacOS()
            ? NativeLibrary.Load(CoreText) : IntPtr.Zero;

        static IntPtr Constant(string name) =>
            Marshal.ReadIntPtr(NativeLibrary.GetExport(CoreTextLibrary, name));

        internal static bool IsAvailable => OperatingSystem.IsMacOS();

        IntPtr _graphicsFont;

        CoreTextFont(IntPtr graphicsFont)
        {
            _graphicsFont = graphicsFont;
            IntPtr font = CreateFont(12);
            try
            {
                FamilyName = CopyString(CTFontCopyFamilyName(font)) ?? "Unknown";
                StyleName = CopyString(CTFontCopyName(font,
                    Constant("kCTFontStyleNameKey"))) ?? "Regular";
            }
            finally
            {
                CFRelease(font);
            }
        }

        public string FamilyName { get; }
        public string StyleName { get; }

        static string CopyString(IntPtr value)
        {
            if (value == IntPtr.Zero)
                return null;
            try
            {
                int byteCount = checked((int)CFStringGetLength(value) * 4 + 1);
                var buffer = new byte[byteCount];
                return CFStringGetCString(value, buffer, buffer.Length, 0x08000100)
                    ? Encoding.UTF8.GetString(buffer, 0, Array.IndexOf(buffer, (byte)0))
                    : null;
            }
            finally
            {
                CFRelease(value);
            }
        }

        internal static bool TryLoad(byte[] data, out CoreTextFont result)
        {
            result = null;
            if (!IsAvailable)
                return false;
            if (data == null || data.Length == 0)
                throw new InvalidDataException("Font data is empty");

            var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
            IntPtr cfData = IntPtr.Zero, provider = IntPtr.Zero, graphicsFont = IntPtr.Zero;
            try
            {
                cfData = CFDataCreate(IntPtr.Zero, pinned.AddrOfPinnedObject(), data.Length);
                if (cfData == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not create font data");
                provider = CGDataProviderCreateWithCFData(cfData);
                if (provider == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not create a data provider");
                graphicsFont = CGFontCreateWithDataProvider(provider);
                if (graphicsFont == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not load the font");
                result = new CoreTextFont(graphicsFont);
                graphicsFont = IntPtr.Zero;
                return true;
            }
            finally
            {
                if (graphicsFont != IntPtr.Zero) CGFontRelease(graphicsFont);
                if (provider != IntPtr.Zero) CGDataProviderRelease(provider);
                if (cfData != IntPtr.Zero) CFRelease(cfData);
                pinned.Free();
            }
        }

        static void ValidateSize(float pixelSize)
        {
            if (!float.IsFinite(pixelSize) || pixelSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(pixelSize));
        }

        IntPtr CreateFont(float pixelSize)
        {
            ValidateSize(pixelSize);
            var font = CTFontCreateWithGraphicsFont(_graphicsFont, pixelSize,
                IntPtr.Zero, IntPtr.Zero);
            if (font == IntPtr.Zero)
                throw new InvalidDataException("CoreText could not create a sized font");
            return font;
        }

        static ushort Glyph(IntPtr font, char character)
        {
            ushort codepoint = character;
            CTFontGetGlyphsForCharacters(font, ref codepoint, out ushort glyph, 1);
            return glyph;
        }

        public FontLineMetricInfo GetLineMetrics(float pixelSize)
        {
            IntPtr font = CreateFont(pixelSize);
            try
            {
                float ascent = (float)CTFontGetAscent(font);
                float descent = (float)CTFontGetDescent(font);
                return new FontLineMetricInfo {
                    Ascender = ascent,
                    Descender = descent,
                    LineHeight = ascent + descent + (float)CTFontGetLeading(font)
                };
            }
            finally { CFRelease(font); }
        }

        public bool ContainsGlyph(float pixelSize, char character)
        {
            IntPtr font = CreateFont(pixelSize);
            try { return Glyph(font, character) != 0; }
            finally { CFRelease(font); }
        }

        public RenderedGlyph RenderGlyph(float pixelSize, char character, FontRenderMode mode)
        {
            if (mode < FontRenderMode.None || mode > FontRenderMode.Monochrome)
                throw new ArgumentOutOfRangeException(nameof(mode));
            IntPtr font = CreateFont(pixelSize);
            try
            {
                ushort glyph = Glyph(font, character);
                CTFontGetAdvancesForGlyphs(font, 0, ref glyph, out CGSize advance, 1);
                CTFontGetBoundingRectsForGlyphs(font, 0, ref glyph, out CGRect bounds, 1);
                int left = checked((int)Math.Floor(bounds.Origin.X));
                int bottom = checked((int)Math.Floor(bounds.Origin.Y));
                int right = checked((int)Math.Ceiling(bounds.Origin.X + bounds.Size.Width));
                int top = checked((int)Math.Ceiling(bounds.Origin.Y + bounds.Size.Height));
                int width = mode == FontRenderMode.None ? 0 : checked(right - left);
                int height = mode == FontRenderMode.None ? 0 : checked(top - bottom);
                if (width < 0 || height < 0)
                    throw new InvalidDataException("CoreText returned invalid glyph bounds");
                var pixels = new byte[checked(width * height)];
                if (pixels.Length != 0)
                    DrawGlyph(font, glyph, left, bottom, width, height, mode, pixels);
                return new RenderedGlyph {
                    AdvanceX = (float)advance.Width,
                    AdvanceY = (float)advance.Height,
                    BearingX = left,
                    BearingY = -top,
                    Width = width,
                    Height = height,
                    Bitmap = pixels
                };
            }
            finally { CFRelease(font); }
        }

        static void DrawGlyph(IntPtr font, ushort glyph, int left, int bottom,
            int width, int height, FontRenderMode mode, byte[] pixels)
        {
            IntPtr colorSpace = CGColorSpaceCreateDeviceGray();
            if (colorSpace == IntPtr.Zero)
                throw new InvalidDataException("CoreText could not create a grayscale color space");
            IntPtr context = IntPtr.Zero;
            var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                context = CGBitmapContextCreate(pinned.AddrOfPinnedObject(),
                    (nuint)width, (nuint)height, 8, (nuint)width, colorSpace, 0);
                if (context == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not create a glyph bitmap");
                CGContextSetGrayFillColor(context, 1, 1);
                CGContextSetShouldAntialias(context,
                    mode == FontRenderMode.Monochrome ? (byte)0 : (byte)1);
                var position = new CGPoint { X = -left, Y = -bottom };
                CTFontDrawGlyphs(font, ref glyph, ref position, 1, context);
            }
            finally
            {
                if (context != IntPtr.Zero) CGContextRelease(context);
                pinned.Free();
                CGColorSpaceRelease(colorSpace);
            }

            // Bitmap contexts start at the lower left; glyph bitmaps are top down.
            var row = new byte[width];
            for (int y = 0; y < height / 2; y++)
            {
                int topRow = y * width;
                int bottomRow = (height - 1 - y) * width;
                Array.Copy(pixels, topRow, row, 0, width);
                Array.Copy(pixels, bottomRow, pixels, topRow, width);
                Array.Copy(row, 0, pixels, bottomRow, width);
            }
            if (mode == FontRenderMode.Monochrome)
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = pixels[i] >= 128 ? (byte)255 : (byte)0;
        }

        public bool TryGetKerning(float pixelSize, char left, char right,
            out float kerningX, out float kerningY)
        {
            kerningX = 0;
            kerningY = 0;
            IntPtr font = CreateFont(pixelSize);
            try
            {
                ushort leftGlyph = Glyph(font, left);
                ushort rightGlyph = Glyph(font, right);
                if (leftGlyph == 0 || rightGlyph == 0)
                    return false;
                CTFontGetAdvancesForGlyphs(font, 0, ref leftGlyph, out CGSize leftAdvance, 1);
                CTFontGetAdvancesForGlyphs(font, 0, ref rightGlyph, out CGSize rightAdvance, 1);
                double pairWidth = MeasurePair(font, left, right);
                double difference = pairWidth - leftAdvance.Width - rightAdvance.Width;
                kerningX = Math.Abs(difference) < 0.01 ? 0 : (float)difference;
                return kerningX != 0;
            }
            finally { CFRelease(font); }
        }

        static double MeasurePair(IntPtr font, char left, char right)
        {
            IntPtr text = IntPtr.Zero, zero = IntPtr.Zero, attributes = IntPtr.Zero;
            IntPtr attributed = IntPtr.Zero, line = IntPtr.Zero;
            try
            {
                text = CFStringCreateWithCharacters(IntPtr.Zero,
                    new ushort[] { left, right }, 2);
                int value = 0;
                zero = CFNumberCreate(IntPtr.Zero, 3, ref value); // kCFNumberSInt32Type
                if (text == IntPtr.Zero || zero == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not prepare kerning text");
                attributes = CFDictionaryCreate(IntPtr.Zero,
                    new[] { Constant("kCTFontAttributeName"), Constant("kCTLigatureAttributeName") },
                    new[] { font, zero }, 2, IntPtr.Zero, IntPtr.Zero);
                if (attributes == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not create text attributes");
                attributed = CFAttributedStringCreate(IntPtr.Zero, text, attributes);
                if (attributed == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not create attributed text");
                line = CTLineCreateWithAttributedString(attributed);
                if (line == IntPtr.Zero)
                    throw new InvalidDataException("CoreText could not measure the glyph pair");
                return CTLineGetTypographicBounds(line, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            }
            finally
            {
                if (line != IntPtr.Zero) CFRelease(line);
                if (attributed != IntPtr.Zero) CFRelease(attributed);
                if (attributes != IntPtr.Zero) CFRelease(attributes);
                if (zero != IntPtr.Zero) CFRelease(zero);
                if (text != IntPtr.Zero) CFRelease(text);
            }
        }

        public void Dispose()
        {
            if (_graphicsFont == IntPtr.Zero)
                return;
            CGFontRelease(_graphicsFont);
            _graphicsFont = IntPtr.Zero;
        }
    }
}
