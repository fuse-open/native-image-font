using System;

namespace FuseOpen.Native.Images
{
    internal static class ImageResizer
    {
        // Catmull-Rom cubic, with a wider footprint when reducing an image.
        static double Cubic(double x)
        {
            x = Math.Abs(x);
            if (x < 1)
                return 1.5 * x * x * x - 2.5 * x * x + 1;
            if (x < 2)
                return -.5 * x * x * x + 2.5 * x * x - 4 * x + 2;
            return 0;
        }

        internal static byte[] Resize(byte[] source, int sourceWidth, int sourceHeight,
                                      PixelFormat format, int width, int height)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException(nameof(width), "Image dimensions must be positive");
            int channels = (int)format;
            if (channels < 1 || channels > 4 ||
                (long)sourceWidth * sourceHeight * channels != source.Length)
                throw new ArgumentException("Unsupported or invalid image pixel data", nameof(source));
            if ((long)width * height * channels > int.MaxValue ||
                (long)width * sourceHeight * 4 > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(width), "Image is too large");
            if (width == sourceWidth && height == sourceHeight)
                return source;

            var horizontal = new double[width * sourceHeight * 4];
            double scaleX = (double)sourceWidth / width;
            double radiusX = 2 * Math.Max(1, scaleX);
            for (int y = 0; y < sourceHeight; y++)
                for (int x = 0; x < width; x++)
                {
                    double center = (x + .5) * scaleX - .5;
                    int start = (int)Math.Ceiling(center - radiusX);
                    int end = (int)Math.Floor(center + radiusX);
                    double weightSum = 0;
                    int target = (y * width + x) * 4;
                    for (int sx = start; sx <= end; sx++)
                    {
                        double weight = Cubic((sx - center) / Math.Max(1, scaleX));
                        if (weight == 0) continue;
                        int clamped = Math.Clamp(sx, 0, sourceWidth - 1);
                        int i = (y * sourceWidth + clamped) * channels;
                        double alpha = channels == 2 || channels == 4
                            ? source[i + channels - 1] / 255.0 : 1;
                        double red = source[i] / 255.0;
                        double green = channels <= 2 ? red : source[i + 1] / 255.0;
                        double blue = channels <= 2 ? red : source[i + 2] / 255.0;
                        horizontal[target] += red * alpha * weight;
                        horizontal[target + 1] += green * alpha * weight;
                        horizontal[target + 2] += blue * alpha * weight;
                        horizontal[target + 3] += alpha * weight;
                        weightSum += weight;
                    }
                    for (int c = 0; c < 4; c++)
                        horizontal[target + c] /= weightSum;
                }

            var result = new byte[width * height * channels];
            double scaleY = (double)sourceHeight / height;
            double radiusY = 2 * Math.Max(1, scaleY);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    double center = (y + .5) * scaleY - .5;
                    int start = (int)Math.Ceiling(center - radiusY);
                    int end = (int)Math.Floor(center + radiusY);
                    double r = 0, g = 0, b = 0, a = 0, weightSum = 0;
                    for (int sy = start; sy <= end; sy++)
                    {
                        double weight = Cubic((sy - center) / Math.Max(1, scaleY));
                        if (weight == 0) continue;
                        int i = (Math.Clamp(sy, 0, sourceHeight - 1) * width + x) * 4;
                        r += horizontal[i] * weight;
                        g += horizontal[i + 1] * weight;
                        b += horizontal[i + 2] * weight;
                        a += horizontal[i + 3] * weight;
                        weightSum += weight;
                    }
                    a = Math.Clamp(a / weightSum, 0, 1);
                    int output = (y * width + x) * channels;
                    if (a > 0)
                    {
                        result[output] = ToByte(r / weightSum / a);
                        if (channels > 2)
                        {
                            result[output + 1] = ToByte(g / weightSum / a);
                            result[output + 2] = ToByte(b / weightSum / a);
                        }
                    }
                    if (channels == 2 || channels == 4)
                        result[output + channels - 1] = ToByte(a);
                }
            return result;
        }

        static byte ToByte(double value)
        {
            return (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
        }

        internal static void DropAlpha(ref byte[] pixels, ref PixelFormat format)
        {
            int channels = (int)format;
            if (channels != 2 && channels != 4)
                return;
            int outputChannels = channels - 1;
            var opaque = new byte[pixels.Length / channels * outputChannels];
            for (int src = 0, dst = 0; src < pixels.Length; src += channels)
                for (int c = 0; c < outputChannels; c++)
                    opaque[dst++] = pixels[src + c];
            pixels = opaque;
            format = outputChannels == 1 ? PixelFormat.L8 :
                                           PixelFormat.RGB888;
        }
    }
}
