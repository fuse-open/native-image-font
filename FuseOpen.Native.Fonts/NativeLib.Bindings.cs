using System;
using System.Runtime.InteropServices;
using static FuseOpen.Native.Internal.NativeLoader;

namespace FuseOpen.Native.Fonts
{
    public static partial class NativeLib
    {
        static void LoadNativeBindings(IntPtr dll)
        {
            uInit = LoadFunction<uInit_>(dll, "_uInit@0");
            uCreate = LoadFunction<uCreate_>(dll, "_uCreate@0");
            uRelease = LoadFunction<uRelease_>(dll, "_uRelease@4");
            uGetErrorString = LoadFunction<uGetErrorString_>(dll, "_uGetErrorString@4");
            uLoadFontFace = LoadFunction<uLoadFontFace_>(dll, "_uLoadFontFace@12");
            uLoadFontFaceFromMemory = LoadFunction<uLoadFontFaceFromMemory_>(dll, "_uLoadFontFaceFromMemory@16");
            uFontFace_GetLineMetrics = LoadFunction<uFontFace_GetLineMetrics_>(dll, "_uFontFace_GetLineMetrics@12");
            uFontFace_GetKerning = LoadFunction<uFontFace_GetKerning_>(dll, "_uFontFace_GetKerning@20");
            uFontFace_ContainsGlyph = LoadFunction<uFontFace_ContainsGlyph_>(dll, "_uFontFace_ContainsGlyph@16");
            uFontFace_RenderGlyph = LoadFunction<uFontFace_RenderGlyph_>(dll, "_uFontFace_RenderGlyph@20");
            uFontFace_ReadGlyphBitmap = LoadFunction<uFontFace_ReadGlyphBitmap_>(dll, "_uFontFace_ReadGlyphBitmap@12");
        }

        internal delegate void uInit_();
        internal static uInit_ uInit;

        internal delegate IntPtr uCreate_();
        internal static uCreate_ uCreate;

        internal delegate void uRelease_(IntPtr handle);
        internal static uRelease_ uRelease;

        internal delegate IntPtr uGetErrorString_(IntPtr handle);
        internal static uGetErrorString_ uGetErrorString;

        internal delegate int uLoadFontFace_(IntPtr handle, [MarshalAs(UnmanagedType.LPWStr)] string filename, out FontFaceInfo result);
        internal static uLoadFontFace_ uLoadFontFace;

        internal delegate int uLoadFontFaceFromMemory_(IntPtr handle, IntPtr data, int size, out FontFaceInfo result);
        internal static uLoadFontFaceFromMemory_ uLoadFontFaceFromMemory;

        internal delegate int uFontFace_GetLineMetrics_(IntPtr handle, float pixelSize, out FontLineMetricInfo result);
        internal static uFontFace_GetLineMetrics_ uFontFace_GetLineMetrics;

        internal delegate int uFontFace_GetKerning_(IntPtr handle, float pixelSize, uint left, uint right, out FontKerningInfo result);
        internal static uFontFace_GetKerning_ uFontFace_GetKerning;

        internal delegate int uFontFace_ContainsGlyph_(IntPtr handle, float pixelSize, uint glyph, out int result);
        internal static uFontFace_ContainsGlyph_ uFontFace_ContainsGlyph;

        internal delegate int uFontFace_RenderGlyph_(IntPtr handle, float pixelSize, uint glyph, [MarshalAs(UnmanagedType.I4)] FontRenderMode mode, out FontGlyphInfo result);
        internal static uFontFace_RenderGlyph_ uFontFace_RenderGlyph;

        internal delegate int uFontFace_ReadGlyphBitmap_(IntPtr handle, [MarshalAs(UnmanagedType.LPArray)] byte[] result, int byteCount);
        internal static uFontFace_ReadGlyphBitmap_ uFontFace_ReadGlyphBitmap;
    }
}
