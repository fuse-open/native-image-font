using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FuseOpen.Native.Fonts
{
    // FreeType's public face and glyph prefixes use 64-bit Unix longs here.
    internal sealed class LibFreeType : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Generic { public IntPtr Data, Finalizer; }

        [StructLayout(LayoutKind.Sequential)]
        struct Box { public long XMin, YMin, XMax, YMax; }

        [StructLayout(LayoutKind.Sequential)]
        struct FaceRecord
        {
            public long NumFaces, FaceIndex, FaceFlags, StyleFlags, NumGlyphs;
            public IntPtr FamilyName, StyleName;
            public int NumFixedSizes;
            public IntPtr AvailableSizes;
            public int NumCharmaps;
            public IntPtr Charmaps;
            public Generic Generic;
            public Box BoundingBox;
            public ushort UnitsPerEm;
            public short Ascender, Descender, Height;
            public short MaxAdvanceWidth, MaxAdvanceHeight;
            public short UnderlinePosition, UnderlineThickness;
            public IntPtr Glyph;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct GlyphMetrics
        {
            public long Width, Height, HoriBearingX, HoriBearingY, HoriAdvance;
            public long VertBearingX, VertBearingY, VertAdvance;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Vector { public long X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct Bitmap
        {
            public uint Rows, Width;
            public int Pitch;
            public IntPtr Buffer;
            public ushort NumGrays;
            public byte PixelMode, PaletteMode;
            public IntPtr Palette;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct GlyphRecord
        {
            public IntPtr Library, Face, Next;
            public uint GlyphIndex;
            public Generic Generic;
            public GlyphMetrics Metrics;
            public long LinearHoriAdvance, LinearVertAdvance;
            public Vector Advance;
            public uint Format;
            public Bitmap Bitmap;
            public int BitmapLeft, BitmapTop;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int InitLibrary(out IntPtr library);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int DoneLibrary(IntPtr library);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int NewMemoryFace(IntPtr library, IntPtr data, long size,
                                   long index, out IntPtr face);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int DoneFace(IntPtr face);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int SetPixelSizes(IntPtr face, uint width, uint height);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate uint GetCharIndex(IntPtr face, ulong codepoint);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int LoadChar(IntPtr face, ulong codepoint, int flags);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int GetKerning(IntPtr face, uint left, uint right, uint mode,
                                out Vector result);

        sealed class Api
        {
            public InitLibrary Init;
            public DoneLibrary Done;
            public NewMemoryFace NewFace;
            public DoneFace ReleaseFace;
            public SetPixelSizes SetSize;
            public GetCharIndex CharIndex;
            public LoadChar LoadGlyph;
            public GetKerning Kerning;
        }

        static readonly Api Functions = IntPtr.Size == 8 &&
            (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) ? Load() : null;

        internal static bool IsAvailable => Functions != null;

        static Api Load()
        {
            var names = OperatingSystem.IsMacOS()
                ? new[] { "libfreetype.6.dylib", "libfreetype.dylib",
                          "/opt/homebrew/opt/freetype/lib/libfreetype.6.dylib",
                          "/usr/local/opt/freetype/lib/libfreetype.6.dylib" }
                : new[] { "libfreetype.so.6", "libfreetype.so" };
            foreach (var name in names)
            {
                IntPtr library;
                if (!NativeLibrary.TryLoad(name, out library))
                    continue;
                try
                {
                    return new Api
                    {
                        Init = Bind<InitLibrary>(library, "FT_Init_FreeType"),
                        Done = Bind<DoneLibrary>(library, "FT_Done_FreeType"),
                        NewFace = Bind<NewMemoryFace>(library, "FT_New_Memory_Face"),
                        ReleaseFace = Bind<DoneFace>(library, "FT_Done_Face"),
                        SetSize = Bind<SetPixelSizes>(library, "FT_Set_Pixel_Sizes"),
                        CharIndex = Bind<GetCharIndex>(library, "FT_Get_Char_Index"),
                        LoadGlyph = Bind<LoadChar>(library, "FT_Load_Char"),
                        Kerning = Bind<GetKerning>(library, "FT_Get_Kerning")
                    };
                }
                catch (EntryPointNotFoundException)
                {
                    NativeLibrary.Free(library);
                }
            }
            return null;
        }

        static T Bind<T>(IntPtr library, string name) where T : Delegate
        {
            return Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));
        }

        IntPtr _library;
        IntPtr _face;
        GCHandle _fontData;

        LibFreeType(IntPtr library, IntPtr face, GCHandle fontData)
        {
            _library = library;
            _face = face;
            _fontData = fontData;
            var record = Marshal.PtrToStructure<FaceRecord>(_face);
            FamilyName = Marshal.PtrToStringUTF8(record.FamilyName) ?? "Unknown";
            StyleName = Marshal.PtrToStringUTF8(record.StyleName) ?? "Regular";
        }

        public string FamilyName { get; }
        public string StyleName { get; }

        internal static bool TryLoad(byte[] data, out LibFreeType result)
        {
            result = null;
            if (Functions == null)
                return false;
            if (data == null || data.Length == 0)
                throw new InvalidDataException("Font data is empty");

            IntPtr library;
            if (Functions.Init(out library) != 0)
                throw new InvalidDataException("FreeType could not initialize");
            var pinned = default(GCHandle);
            IntPtr face = IntPtr.Zero;
            try
            {
                var owned = (byte[])data.Clone();
                pinned = GCHandle.Alloc(owned, GCHandleType.Pinned);
                if (Functions.NewFace(library, pinned.AddrOfPinnedObject(), owned.Length, 0,
                                      out face) != 0)
                    throw new InvalidDataException("FreeType could not load the font");
                result = new LibFreeType(library, face, pinned);
                return true;
            }
            catch
            {
                if (face != IntPtr.Zero)
                    Functions.ReleaseFace(face);
                if (pinned.IsAllocated)
                    pinned.Free();
                Functions.Done(library);
                throw;
            }
        }

        FaceRecord Face => Marshal.PtrToStructure<FaceRecord>(_face);

        public FontLineMetricInfo GetLineMetrics(float pixelSize)
        {
            ValidateSize(pixelSize);
            var face = Face;
            if (face.UnitsPerEm == 0)
                throw new InvalidDataException("Font has no units per em");
            var scale = pixelSize / face.UnitsPerEm;
            return new FontLineMetricInfo
            {
                Ascender = face.Ascender * scale,
                Descender = -face.Descender * scale,
                LineHeight = face.Height * scale
            };
        }

        public bool ContainsGlyph(float pixelSize, char glyph)
        {
            ValidateSize(pixelSize);
            return Functions.CharIndex(_face, glyph) != 0;
        }

        void SetSize(float pixelSize)
        {
            ValidateSize(pixelSize);
            if (pixelSize < 1 || pixelSize > uint.MaxValue ||
                Functions.SetSize(_face, 0, (uint)pixelSize) != 0)
                throw new InvalidDataException("FreeType could not set the font size");
        }

        static void ValidateSize(float pixelSize)
        {
            if (float.IsNaN(pixelSize) || float.IsInfinity(pixelSize) || pixelSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(pixelSize));
        }

        public bool TryGetKerning(float pixelSize, char left, char right,
                                  out float kerningX, out float kerningY)
        {
            SetSize(pixelSize);
            Vector value;
            if (Functions.Kerning(_face, Functions.CharIndex(_face, left),
                                  Functions.CharIndex(_face, right), 0, out value) != 0)
                throw new InvalidDataException("FreeType could not read kerning");
            kerningX = value.X / 64f;
            kerningY = value.Y / 64f;
            return kerningX != 0 || kerningY != 0;
        }

        public RenderedGlyph RenderGlyph(float pixelSize, char glyph, FontRenderMode mode)
        {
            SetSize(pixelSize);
            if (mode < FontRenderMode.None || mode > FontRenderMode.Monochrome)
                throw new ArgumentOutOfRangeException(nameof(mode));
            int flags = mode == FontRenderMode.None ? 0 :
                mode == FontRenderMode.Monochrome ? 4 | 4096 : 4;
            if (Functions.LoadGlyph(_face, glyph, flags) != 0)
                throw new InvalidDataException("FreeType could not render the glyph");
            var slot = Marshal.PtrToStructure<GlyphRecord>(Face.Glyph);
            int width = mode == FontRenderMode.None ? 0 : checked((int)slot.Bitmap.Width);
            int height = mode == FontRenderMode.None ? 0 : checked((int)slot.Bitmap.Rows);
            var pixels = new byte[checked(width * height)];
            if (pixels.Length != 0)
            {
                int pitch = slot.Bitmap.Pitch;
                int rowSize = slot.Bitmap.PixelMode == 1 ? (width + 7) / 8 : width;
                if (slot.Bitmap.Buffer == IntPtr.Zero || pitch == int.MinValue ||
                    (slot.Bitmap.PixelMode != 1 && slot.Bitmap.PixelMode != 2) ||
                    Math.Abs(pitch) < rowSize)
                    throw new InvalidDataException("Unsupported FreeType glyph bitmap");
                var row = new byte[rowSize];
                for (int y = 0; y < height; ++y)
                {
                    int sourceRow = pitch < 0 ? height - 1 - y : y;
                    Marshal.Copy(IntPtr.Add(slot.Bitmap.Buffer, sourceRow * pitch), row, 0, rowSize);
                    for (int x = 0; x < width; ++x)
                        pixels[y * width + x] = slot.Bitmap.PixelMode == 1
                            ? (byte)((row[x >> 3] & (0x80 >> (x & 7))) != 0 ? 255 : 0)
                            : row[x];
                }
            }
            return new RenderedGlyph
            {
                AdvanceX = slot.Advance.X / 64f,
                AdvanceY = slot.Advance.Y / 64f,
                BearingX = slot.BitmapLeft,
                BearingY = -slot.BitmapTop,
                Width = width,
                Height = height,
                Bitmap = pixels
            };
        }

        public void Dispose()
        {
            if (_face == IntPtr.Zero)
                return;
            Functions.ReleaseFace(_face);
            Functions.Done(_library);
            _fontData.Free();
            _face = IntPtr.Zero;
            _library = IntPtr.Zero;
        }
    }
}
