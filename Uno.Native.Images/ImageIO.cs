using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Uno.Native.Images
{
    internal static class ImageIO
    {
        const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string ImageIOLibrary = "/System/Library/Frameworks/ImageIO.framework/ImageIO";
        const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        [StructLayout(LayoutKind.Sequential)]
        struct CGRect
        {
            public double X, Y, Width, Height;
        }

        [DllImport(CoreFoundation)]
        static extern IntPtr CFDataCreate(IntPtr allocator, IntPtr bytes, nint length);

        [DllImport(CoreFoundation)]
        static extern void CFRelease(IntPtr value);

        [DllImport(ImageIOLibrary)]
        static extern IntPtr CGImageSourceCreateWithData(IntPtr data, IntPtr options);

        [DllImport(ImageIOLibrary)]
        static extern IntPtr CGImageSourceCreateImageAtIndex(IntPtr source, nuint index, IntPtr options);

        [DllImport(CoreGraphics)]
        static extern nuint CGImageGetWidth(IntPtr image);

        [DllImport(CoreGraphics)]
        static extern nuint CGImageGetHeight(IntPtr image);

        [DllImport(CoreGraphics)]
        static extern IntPtr CGColorSpaceCreateDeviceRGB();

        [DllImport(CoreGraphics)]
        static extern void CGColorSpaceRelease(IntPtr colorSpace);

        [DllImport(CoreGraphics)]
        static extern IntPtr CGBitmapContextCreate(IntPtr data, nuint width, nuint height,
            nuint bitsPerComponent, nuint bytesPerRow, IntPtr colorSpace, uint bitmapInfo);

        [DllImport(CoreGraphics)]
        static extern void CGContextDrawImage(IntPtr context, CGRect rect, IntPtr image);

        [DllImport(CoreGraphics)]
        static extern void CGContextRelease(IntPtr context);

        [DllImport(CoreGraphics)]
        static extern void CGImageRelease(IntPtr image);

        internal static bool IsAvailable => OperatingSystem.IsMacOS();

        internal static bool TryDecode(byte[] data, out ImageInfo info, out byte[] pixels)
        {
            info = default;
            pixels = null;
            if (!IsAvailable || !ImageData.IsPngOrJpeg(data))
                return false;

            var input = GCHandle.Alloc(data, GCHandleType.Pinned);
            IntPtr cfData = IntPtr.Zero, source = IntPtr.Zero, image = IntPtr.Zero;
            IntPtr colorSpace = IntPtr.Zero, context = IntPtr.Zero;
            try
            {
                cfData = CFDataCreate(IntPtr.Zero, input.AddrOfPinnedObject(), data.Length);
                if (cfData == IntPtr.Zero)
                    throw new InvalidDataException("ImageIO could not create image data");
                source = CGImageSourceCreateWithData(cfData, IntPtr.Zero);
                if (source == IntPtr.Zero)
                    throw new InvalidDataException("ImageIO could not read the image");
                image = CGImageSourceCreateImageAtIndex(source, 0, IntPtr.Zero);
                if (image == IntPtr.Zero)
                    throw new InvalidDataException("ImageIO could not decode the image");

                var width = CGImageGetWidth(image);
                var height = CGImageGetHeight(image);
                if (width == 0 || height == 0 || width > int.MaxValue ||
                    height > int.MaxValue || (ulong)width * (ulong)height * 4 > int.MaxValue)
                    throw new InvalidDataException("Image dimensions are invalid or too large");

                pixels = new byte[(int)((ulong)width * (ulong)height * 4)];
                colorSpace = CGColorSpaceCreateDeviceRGB();
                if (colorSpace == IntPtr.Zero)
                    throw new InvalidDataException("ImageIO could not create RGB color space");
                var output = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                try
                {
                    // Premultiplied-last RGBA, with bytes in RGBA order.
                    const uint bitmapInfo = 1 | (4u << 12);
                    context = CGBitmapContextCreate(output.AddrOfPinnedObject(), width, height,
                        8, width * 4, colorSpace, bitmapInfo);
                    if (context == IntPtr.Zero)
                        throw new InvalidDataException("ImageIO could not create a bitmap context");
                    CGContextDrawImage(context, new CGRect {
                        Width = (double)width, Height = (double)height
                    }, image);
                }
                finally
                {
                    if (context != IntPtr.Zero)
                        CGContextRelease(context);
                    output.Free();
                }

                // The public image buffer uses straight alpha.
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    int alpha = pixels[i + 3];
                    if (alpha > 0 && alpha < 255)
                        for (int channel = 0; channel < 3; channel++)
                            pixels[i + channel] = (byte)Math.Min(255,
                                (pixels[i + channel] * 255 + alpha / 2) / alpha);
                }
                info = new ImageInfo {
                    Width = (int)width,
                    Height = (int)height,
                    PixelFormat = PixelFormat.RGBA8888
                };
                return true;
            }
            finally
            {
                if (colorSpace != IntPtr.Zero) CGColorSpaceRelease(colorSpace);
                if (image != IntPtr.Zero) CGImageRelease(image);
                if (source != IntPtr.Zero) CFRelease(source);
                if (cfData != IntPtr.Zero) CFRelease(cfData);
                input.Free();
            }
        }
    }
}
