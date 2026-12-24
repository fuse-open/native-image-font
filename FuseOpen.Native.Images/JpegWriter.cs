using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FuseOpen.Native.Images
{
    public static class JpegWriter
    {
        public static void Save(Stream output, int width, int height,
                                PixelFormat format, byte[] pixels)
        {
            ArgumentNullException.ThrowIfNull(output);
            if (width <= 0 || height <= 0 || (long)width * height * (int)format != pixels.Length)
                throw new ArgumentException("Invalid image pixel data", nameof(pixels));
            var rgb = ToRgb(pixels, format);
            byte[] encoded;
            if (!Wic.TryEncodeJpeg(rgb, width, height, out encoded) &&
                !ImageIO.TryEncodeJpeg(rgb, width, height, out encoded) &&
                !LibJpegTurbo.TryEncode(rgb, width, height, 90, out encoded))
                encoded = EncodeWithStb(rgb, width, height, 90);
            output.Write(encoded, 0, encoded.Length);
        }

        static byte[] ToRgb(byte[] pixels, PixelFormat format)
        {
            int channels = (int)format;
            if (channels == 3)
                return pixels;
            if (channels < 1 || channels > 4)
                throw new NotSupportedException("Unsupported pixel format for JPEG");
            var rgb = new byte[pixels.Length / channels * 3];
            for (int src = 0, dst = 0; src < pixels.Length; src += channels, dst += 3)
            {
                rgb[dst] = pixels[src];
                rgb[dst + 1] = channels <= 2 ? pixels[src] : pixels[src + 1];
                rgb[dst + 2] = channels <= 2 ? pixels[src] : pixels[src + 2];
            }
            return rgb;
        }

        static byte[] EncodeWithStb(byte[] pixels, int width, int height, int quality)
        {
            if (!NativeLib.IsInitialized)
                NativeLib.Initialize();
            IntPtr encoded;
            int size;
            if (NativeLib.uEncodeJpeg(pixels, width, height, quality, out encoded, out size) != 0)
                throw new InvalidDataException("JPEG encoding failed");
            try
            {
                var result = new byte[size];
                Marshal.Copy(encoded, result, 0, size);
                return result;
            }
            finally
            {
                NativeLib.uFreeEncodedImage(encoded);
            }
        }
    }
}
