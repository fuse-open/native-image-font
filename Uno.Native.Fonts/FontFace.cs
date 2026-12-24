using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;
using Uno.Native.Internal;

namespace Uno.Native.Fonts
{
    public class FontFace : NativeObject
    {
        LibFreeType _freeType;
        CoreTextFont _coreText;
        DirectWriteFont _directWrite;

        public string FamilyName
        {
            get;
            private set;
        }

        public string StyleName
        {
            get;
            private set;
        }

        public static bool IsBackendAvailable(FontBackend backend)
        {
            switch (backend)
            {
                case FontBackend.Auto: return true;
                case FontBackend.CoreText: return CoreTextFont.IsAvailable;
                case FontBackend.DirectWrite: return DirectWriteFont.IsAvailable;
                case FontBackend.FreeType: return LibFreeType.IsAvailable;
                case FontBackend.Stb: return NativeLib.IsInitialized;
                default: throw new ArgumentOutOfRangeException(nameof(backend));
            }
        }

        public FontFace(string filename, FontBackend backend = FontBackend.Auto)
            : this(File.ReadAllBytes(filename), backend)
        {
        }

        public FontFace(byte[] bytes, FontBackend backend = FontBackend.Auto) : base(false)
        {
            if (backend != FontBackend.Stb)
            {
                if (backend != FontBackend.Auto && backend != FontBackend.FreeType &&
                    backend != FontBackend.CoreText && backend != FontBackend.DirectWrite)
                    throw new ArgumentOutOfRangeException(nameof(backend));
                if (backend == FontBackend.CoreText && !CoreTextFont.IsAvailable)
                    throw new NotSupportedException("CoreText is unavailable");
                if ((backend == FontBackend.Auto || backend == FontBackend.CoreText) &&
                    CoreTextFont.TryLoad(bytes, out _coreText))
                {
                    FamilyName = _coreText.FamilyName;
                    StyleName = _coreText.StyleName;
                    return;
                }
                if (backend == FontBackend.DirectWrite && !DirectWriteFont.IsAvailable)
                    throw new NotSupportedException("DirectWrite is unavailable");
                if ((backend == FontBackend.Auto || backend == FontBackend.DirectWrite) &&
                    DirectWriteFont.TryLoad(bytes, out _directWrite))
                {
                    FamilyName = _directWrite.FamilyName;
                    StyleName = _directWrite.StyleName;
                    return;
                }
                if (backend == FontBackend.FreeType && !LibFreeType.IsAvailable)
                    throw new NotSupportedException("FreeType is unavailable");
                if (backend != FontBackend.CoreText && backend != FontBackend.DirectWrite &&
                    LibFreeType.TryLoad(bytes, out _freeType))
                {
                    FamilyName = _freeType.FamilyName;
                    StyleName = _freeType.StyleName;
                    return;
                }
            }

            CreateNativeHandle();
            var ptr = GCHandle.Alloc(bytes, GCHandleType.Pinned);

            try
            {
                FontFaceInfo result;
                CheckError(NativeLib.uLoadFontFaceFromMemory(Handle, ptr.AddrOfPinnedObject(), bytes.Length, out result));

                FamilyName = GetStringValue(result.FamilyName);
                StyleName = GetStringValue(result.StyleName);
            }
            finally
            {
                ptr.Free();
            }
        }

        public FontFace(Stream stream, FontBackend backend = FontBackend.Auto)
            : this(stream.ReadAllBytes(), backend)
        {
        }

        public float GetAscender(float pixelSize)
        {
            if (_directWrite != null)
                return _directWrite.GetLineMetrics(pixelSize).Ascender;
            if (_coreText != null)
                return _coreText.GetLineMetrics(pixelSize).Ascender;
            if (_freeType != null)
                return _freeType.GetLineMetrics(pixelSize).Ascender;
            FontLineMetricInfo result;
            CheckError(NativeLib.uFontFace_GetLineMetrics(Handle, pixelSize, out result));
            return result.Ascender;
        }

        public float GetDescender(float pixelSize)
        {
            if (_directWrite != null)
                return _directWrite.GetLineMetrics(pixelSize).Descender;
            if (_coreText != null)
                return _coreText.GetLineMetrics(pixelSize).Descender;
            if (_freeType != null)
                return _freeType.GetLineMetrics(pixelSize).Descender;
            FontLineMetricInfo result;
            CheckError(NativeLib.uFontFace_GetLineMetrics(Handle, pixelSize, out result));
            return result.Descender;
        }

        public float GetLineHeight(float pixelSize)
        {
            if (_directWrite != null)
                return _directWrite.GetLineMetrics(pixelSize).LineHeight;
            if (_coreText != null)
                return _coreText.GetLineMetrics(pixelSize).LineHeight;
            if (_freeType != null)
                return _freeType.GetLineMetrics(pixelSize).LineHeight;
            FontLineMetricInfo result;
            CheckError(NativeLib.uFontFace_GetLineMetrics(Handle, pixelSize, out result));
            return result.LineHeight;
        }

        public bool ContainsGlyph(float pixelSize, char glyph)
        {
            if (_directWrite != null)
                return _directWrite.ContainsGlyph(pixelSize, glyph);
            if (_coreText != null)
                return _coreText.ContainsGlyph(pixelSize, glyph);
            if (_freeType != null)
                return _freeType.ContainsGlyph(pixelSize, glyph);
            int result;
            CheckError(NativeLib.uFontFace_ContainsGlyph(Handle, pixelSize, glyph, out result));
            return result != 0;
        }

        public RenderedGlyph RenderGlyph(float pixelSize, char glyph, FontRenderMode mode)
        {
            if (_directWrite != null)
                return _directWrite.RenderGlyph(pixelSize, glyph, mode);
            if (_coreText != null)
                return _coreText.RenderGlyph(pixelSize, glyph, mode);
            if (_freeType != null)
                return _freeType.RenderGlyph(pixelSize, glyph, mode);
            FontGlyphInfo result;
            CheckError(NativeLib.uFontFace_RenderGlyph(Handle, pixelSize, glyph, mode, out result));

            var bitmap = new byte[result.BitmapWidth * result.BitmapHeight];
            CheckError(NativeLib.uFontFace_ReadGlyphBitmap(Handle, bitmap, bitmap.Length));

            return new RenderedGlyph
            {
                AdvanceX = result.AdvanceX,
                AdvanceY = result.AdvanceY,
                BearingX = result.BearingX,
                BearingY = result.BearingY,
                Width = result.BitmapWidth,
                Height = result.BitmapHeight,
                Bitmap = bitmap
            };
        }

        public bool TryGetKerning(float pixelSize, char left, char right, out float kerningX, out float kerningY)
        {
            if (_directWrite != null)
                return _directWrite.TryGetKerning(pixelSize, left, right, out kerningX, out kerningY);
            if (_coreText != null)
                return _coreText.TryGetKerning(pixelSize, left, right, out kerningX, out kerningY);
            if (_freeType != null)
                return _freeType.TryGetKerning(pixelSize, left, right, out kerningX, out kerningY);
            FontKerningInfo result;
            CheckError(NativeLib.uFontFace_GetKerning(Handle, pixelSize, left, right, out result));
            kerningX = result.KerningX;
            kerningY = result.KerningY;
            return kerningX != 0 || kerningY != 0;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _freeType != null)
            {
                _freeType.Dispose();
                _freeType = null;
            }
            if (disposing && _coreText != null)
            {
                _coreText.Dispose();
                _coreText = null;
            }
            if (disposing && _directWrite != null)
            {
                _directWrite.Dispose();
                _directWrite = null;
            }
            base.Dispose(disposing);
        }
    }
}
