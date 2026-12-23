using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Uno.Native.Fonts
{
    internal sealed class DirectWriteFont : IDisposable
    {
        static readonly Guid Factory5Id = new Guid("958db99a-be2a-4f09-af7d-65189803d1d3");
        static readonly Guid FontFace1Id = new Guid("a71efdb4-9fdb-4838-ad90-cfc3be8c3daf");

        [StructLayout(LayoutKind.Sequential)]
        struct FontMetrics
        {
            public ushort UnitsPerEm, Ascent, Descent;
            public short LineGap;
            public ushort CapHeight, XHeight;
            public short UnderlinePosition;
            public ushort UnderlineThickness;
            public short StrikethroughPosition;
            public ushort StrikethroughThickness;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct GlyphMetrics
        {
            public int LeftSideBearing;
            public uint AdvanceWidth;
            public int RightSideBearing, TopSideBearing;
            public uint AdvanceHeight;
            public int BottomSideBearing, VerticalOriginY;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct GlyphRun
        {
            public IntPtr FontFace;
            public float FontEmSize;
            public uint GlyphCount;
            public IntPtr GlyphIndices, GlyphAdvances, GlyphOffsets;
            public int IsSideways;
            public uint BidiLevel;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("dwrite.dll")]
        static extern int DWriteCreateFactory(int factoryType, ref Guid iid,
            out IntPtr factory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateInMemoryLoader(IntPtr factory, out IntPtr loader);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int RegisterLoader(IntPtr factory, IntPtr loader);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateMemoryFile(IntPtr loader, IntPtr factory, IntPtr data,
            uint dataSize, IntPtr owner, out IntPtr file);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int AnalyzeFile(IntPtr file, out int supported, out int fileType,
            out int faceType, out uint faceCount);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateFace(IntPtr factory, int faceType, uint fileCount,
            [In] IntPtr[] files, uint faceIndex, uint simulations, out IntPtr face);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void GetMetrics(IntPtr face, out FontMetrics metrics);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetGlyphIndices(IntPtr face, ref uint codepoint, uint count,
            out ushort glyph);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetDesignGlyphMetrics(IntPtr face, ref ushort glyph, uint count,
            out GlyphMetrics metrics, int sideways);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetKerningAdjustments(IntPtr face, uint count,
            [In] ushort[] glyphs, [Out] int[] adjustments);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateGlyphAnalysis(IntPtr factory, ref GlyphRun run,
            IntPtr transform, int renderingMode, int measuringMode, int gridFitMode,
            int antialiasMode, float baselineX, float baselineY, out IntPtr analysis);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetTextureBounds(IntPtr analysis, int textureType, out Rect bounds);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateAlphaTexture(IntPtr analysis, int textureType,
            ref Rect bounds, [Out] byte[] values, uint bufferSize);

        static T Method<T>(IntPtr instance, int slot) where T : Delegate
        {
            var vtable = Marshal.ReadIntPtr(instance);
            return Marshal.GetDelegateForFunctionPointer<T>(
                Marshal.ReadIntPtr(vtable, slot * IntPtr.Size));
        }

        static readonly bool Available = CheckAvailable();
        internal static bool IsAvailable => Available;

        static bool CheckAvailable()
        {
            if (!OperatingSystem.IsWindows())
                return false;
            try
            {
                var iid = Factory5Id;
                int hr = DWriteCreateFactory(1, ref iid, out IntPtr factory);
                if (hr < 0)
                    return false;
                Marshal.Release(factory);
                return true;
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        IntPtr _factory, _loader, _file, _face, _face1;
        bool _registered;
        FontMetrics _metrics;

        DirectWriteFont() { }

        public string FamilyName { get; private set; }
        public string StyleName { get; private set; }

        internal static bool TryLoad(byte[] data, out DirectWriteFont result)
        {
            result = null;
            if (!IsAvailable)
                return false;
            if (data == null || data.Length == 0)
                throw new InvalidDataException("Font data is empty");

            var font = new DirectWriteFont();
            var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var iid = Factory5Id;
                Marshal.ThrowExceptionForHR(DWriteCreateFactory(1, ref iid,
                    out font._factory)); // isolated factory
                Marshal.ThrowExceptionForHR(Method<CreateInMemoryLoader>(font._factory, 44)(
                    font._factory, out font._loader));
                Marshal.ThrowExceptionForHR(Method<RegisterLoader>(font._factory, 13)(
                    font._factory, font._loader));
                font._registered = true;
                // A null owner makes DirectWrite copy the bytes into its own buffer.
                Marshal.ThrowExceptionForHR(Method<CreateMemoryFile>(font._loader, 4)(
                    font._loader, font._factory, pinned.AddrOfPinnedObject(),
                    (uint)data.Length, IntPtr.Zero, out font._file));
                Marshal.ThrowExceptionForHR(Method<AnalyzeFile>(font._file, 5)(font._file,
                    out int supported, out int fileType, out int faceType, out uint faceCount));
                if (supported == 0 || faceCount == 0)
                    throw new InvalidDataException("DirectWrite does not support this font");
                Marshal.ThrowExceptionForHR(Method<CreateFace>(font._factory, 9)(
                    font._factory, faceType, 1, new[] { font._file }, 0, 0,
                    out font._face));
                Method<GetMetrics>(font._face, 8)(font._face, out font._metrics);
                if (font._metrics.UnitsPerEm == 0)
                    throw new InvalidDataException("Font has no units per em");

                var face1Id = FontFace1Id;
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(font._face,
                    in face1Id, out font._face1));
                font.FamilyName = OpenTypeName(data, 1) ?? "Unknown";
                font.StyleName = OpenTypeName(data, 2) ?? "Regular";
                result = font;
                return true;
            }
            catch
            {
                font.Dispose();
                throw;
            }
            finally
            {
                pinned.Free();
            }
        }

        static void ValidateSize(float pixelSize)
        {
            if (!float.IsFinite(pixelSize) || pixelSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(pixelSize));
        }

        public FontLineMetricInfo GetLineMetrics(float pixelSize)
        {
            ValidateSize(pixelSize);
            float scale = pixelSize / _metrics.UnitsPerEm;
            return new FontLineMetricInfo {
                Ascender = _metrics.Ascent * scale,
                Descender = _metrics.Descent * scale,
                LineHeight = (_metrics.Ascent + _metrics.Descent + _metrics.LineGap) * scale
            };
        }

        ushort Glyph(char character)
        {
            uint codepoint = character;
            Marshal.ThrowExceptionForHR(Method<GetGlyphIndices>(_face, 11)(
                _face, ref codepoint, 1, out ushort glyph));
            return glyph;
        }

        public bool ContainsGlyph(float pixelSize, char character)
        {
            ValidateSize(pixelSize);
            return Glyph(character) != 0;
        }

        public RenderedGlyph RenderGlyph(float pixelSize, char character, FontRenderMode mode)
        {
            ValidateSize(pixelSize);
            if (mode < FontRenderMode.None || mode > FontRenderMode.Monochrome)
                throw new ArgumentOutOfRangeException(nameof(mode));
            ushort glyph = Glyph(character);
            Marshal.ThrowExceptionForHR(Method<GetDesignGlyphMetrics>(_face, 10)(
                _face, ref glyph, 1, out GlyphMetrics metrics, 0));

            const int aliasedTexture = 0;
            const int clearTypeTexture = 1;
            const int aliasedRendering = 1;
            const int naturalSymmetricRendering = 5;
            const int gridFitEnabled = 2;
            const int clearTypeAntialias = 0;
            // IDWriteFactory2 (slot 30) accepts an explicit antialias mode.
            int textureType = mode == FontRenderMode.Monochrome ? aliasedTexture : clearTypeTexture;
            int renderingMode = mode == FontRenderMode.Monochrome
                ? aliasedRendering : naturalSymmetricRendering;
            var glyphs = new[] { glyph };
            var pinned = GCHandle.Alloc(glyphs, GCHandleType.Pinned);
            IntPtr analysis = IntPtr.Zero;
            try
            {
                var run = new GlyphRun {
                    FontFace = _face,
                    FontEmSize = pixelSize,
                    GlyphCount = 1,
                    GlyphIndices = pinned.AddrOfPinnedObject()
                };
                Marshal.ThrowExceptionForHR(Method<CreateGlyphAnalysis>(_factory, 30)(
                    _factory, ref run, IntPtr.Zero, renderingMode, 0,
                    gridFitEnabled, clearTypeAntialias, 0, 0,
                    out analysis));
                Marshal.ThrowExceptionForHR(Method<GetTextureBounds>(analysis, 3)(
                    analysis, textureType, out Rect bounds));
                if (mode == FontRenderMode.Normal &&
                    (bounds.Right <= bounds.Left || bounds.Bottom <= bounds.Top))
                {
                    // Some glyphs have no ClearType texture. Retry with the
                    // one-byte texture instead of returning an empty bitmap.
                    Marshal.Release(analysis);
                    analysis = IntPtr.Zero;
                    textureType = aliasedTexture;
                    Marshal.ThrowExceptionForHR(Method<CreateGlyphAnalysis>(_factory, 30)(
                        _factory, ref run, IntPtr.Zero, aliasedRendering, 0,
                        gridFitEnabled, clearTypeAntialias, 0, 0,
                        out analysis));
                    Marshal.ThrowExceptionForHR(Method<GetTextureBounds>(analysis, 3)(
                        analysis, textureType, out bounds));
                }
                int width = checked(bounds.Right - bounds.Left);
                int height = checked(bounds.Bottom - bounds.Top);
                if (width < 0 || height < 0 || (long)width * height > int.MaxValue)
                    throw new InvalidDataException("DirectWrite returned invalid glyph bounds");

                var bitmap = new byte[mode == FontRenderMode.None ? 0 : width * height];
                if (bitmap.Length != 0)
                {
                    if (textureType == aliasedTexture)
                        Marshal.ThrowExceptionForHR(Method<CreateAlphaTexture>(analysis, 4)(
                            analysis, textureType, ref bounds, bitmap, (uint)bitmap.Length));
                    else
                    {
                        var clearType = new byte[checked(bitmap.Length * 3)];
                        Marshal.ThrowExceptionForHR(Method<CreateAlphaTexture>(analysis, 4)(
                            analysis, textureType, ref bounds, clearType, (uint)clearType.Length));
                        for (int i = 0; i < bitmap.Length; i++)
                            bitmap[i] = (byte)((clearType[i * 3] + clearType[i * 3 + 1] +
                                                clearType[i * 3 + 2] + 1) / 3);
                    }
                }
                return new RenderedGlyph {
                    AdvanceX = metrics.AdvanceWidth * pixelSize / _metrics.UnitsPerEm,
                    AdvanceY = 0,
                    BearingX = bounds.Left,
                    BearingY = bounds.Top,
                    Width = mode == FontRenderMode.None ? 0 : width,
                    Height = mode == FontRenderMode.None ? 0 : height,
                    PixelFormat = FontPixelFormat.L_8_UInt_Normalize,
                    Bitmap = bitmap
                };
            }
            finally
            {
                if (analysis != IntPtr.Zero) Marshal.Release(analysis);
                pinned.Free();
            }
        }

        public bool TryGetKerning(float pixelSize, char left, char right,
            out float kerningX, out float kerningY)
        {
            ValidateSize(pixelSize);
            kerningX = 0;
            kerningY = 0;
            var glyphs = new[] { Glyph(left), Glyph(right) };
            if (glyphs[0] == 0 || glyphs[1] == 0)
                return false;
            var adjustments = new int[2];
            Marshal.ThrowExceptionForHR(Method<GetKerningAdjustments>(_face1, 25)(
                _face1, 2, glyphs, adjustments));
            kerningX = adjustments[0] * pixelSize / _metrics.UnitsPerEm;
            return kerningX != 0;
        }

        static string OpenTypeName(byte[] data, ushort nameId)
        {
            int offset = 0;
            if (!Fits(data, 0, 12)) return null;
            if (data[0] == 't' && data[1] == 't' && data[2] == 'c' && data[3] == 'f')
            {
                if (!Fits(data, 0, 16)) return null;
                if (Read32(data, 8) == 0) return null;
                uint firstFace = Read32(data, 12);
                if (firstFace > int.MaxValue) return null;
                offset = (int)firstFace;
            }
            if (!Fits(data, offset, 12)) return null;
            int tableCount = Read16(data, offset + 4);
            int nameTable = -1;
            for (int i = 0; i < tableCount; i++)
            {
                long record = (long)offset + 12 + i * 16L;
                if (!Fits(data, record, 16)) return null;
                int at = (int)record;
                if (data[at] != 'n' || data[at + 1] != 'a' ||
                    data[at + 2] != 'm' || data[at + 3] != 'e') continue;
                uint location = Read32(data, at + 8);
                if (location > int.MaxValue) return null;
                nameTable = (int)location;
                break;
            }
            if (!Fits(data, nameTable, 6)) return null;
            int count = Read16(data, nameTable + 2);
            long strings = (long)nameTable + Read16(data, nameTable + 4);
            string best = null;
            int bestScore = -1;
            for (int i = 0; i < count; i++)
            {
                long record = (long)nameTable + 6 + i * 12L;
                if (!Fits(data, record, 12)) break;
                int at = (int)record;
                if (Read16(data, at + 6) != nameId) continue;
                int platform = Read16(data, at);
                if (platform != 0 && platform != 3) continue;
                int length = Read16(data, at + 8);
                long text = strings + Read16(data, at + 10);
                if ((length & 1) != 0 || !Fits(data, text, length)) continue;
                string value = Encoding.BigEndianUnicode.GetString(data, (int)text, length)
                    .TrimEnd('\0');
                if (value.Length == 0) continue;
                int score = platform == 3 && Read16(data, at + 4) == 0x409 ? 3 :
                    platform == 0 ? 2 : 1;
                if (score > bestScore) { best = value; bestScore = score; }
            }
            return best;
        }

        static bool Fits(byte[] data, long offset, long length) =>
            offset >= 0 && length >= 0 && offset <= data.Length && length <= data.Length - offset;

        static ushort Read16(byte[] data, int offset) =>
            (ushort)((data[offset] << 8) | data[offset + 1]);

        static uint Read32(byte[] data, int offset) =>
            ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) |
            ((uint)data[offset + 2] << 8) | data[offset + 3];

        public void Dispose()
        {
            if (_face1 != IntPtr.Zero) { Marshal.Release(_face1); _face1 = IntPtr.Zero; }
            if (_face != IntPtr.Zero) { Marshal.Release(_face); _face = IntPtr.Zero; }
            if (_file != IntPtr.Zero) { Marshal.Release(_file); _file = IntPtr.Zero; }
            if (_registered)
            {
                Method<RegisterLoader>(_factory, 14)(_factory, _loader);
                _registered = false;
            }
            if (_loader != IntPtr.Zero) { Marshal.Release(_loader); _loader = IntPtr.Zero; }
            if (_factory != IntPtr.Zero) { Marshal.Release(_factory); _factory = IntPtr.Zero; }
        }
    }
}
