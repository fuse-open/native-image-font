using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FuseOpen.Native.Images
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

        [DllImport(CoreFoundation)]
        static extern IntPtr CFDataCreateMutable(IntPtr allocator, nint capacity);

        [DllImport(CoreFoundation)]
        static extern nint CFDataGetLength(IntPtr data);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFDataGetBytePtr(IntPtr data);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string value, uint encoding);

        [DllImport(ImageIOLibrary)]
        static extern IntPtr CGImageSourceCreateWithData(IntPtr data, IntPtr options);

        [DllImport(ImageIOLibrary)]
        static extern IntPtr CGImageSourceCreateImageAtIndex(IntPtr source, nuint index, IntPtr options);

        [DllImport(ImageIOLibrary)]
        static extern IntPtr CGImageDestinationCreateWithData(IntPtr data, IntPtr type,
                                                               nuint count, IntPtr options);

        [DllImport(ImageIOLibrary)]
        static extern void CGImageDestinationAddImage(IntPtr destination, IntPtr image,
                                                      IntPtr properties);

        [DllImport(ImageIOLibrary)]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool CGImageDestinationFinalize(IntPtr destination);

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

        [DllImport(CoreGraphics)]
        static extern IntPtr CGDataProviderCreateWithData(IntPtr info, IntPtr data,
                                                           nint size, IntPtr releaseData);

        [DllImport(CoreGraphics)]
        static extern void CGDataProviderRelease(IntPtr provider);

        [DllImport(CoreGraphics)]
        static extern IntPtr CGImageCreate(nuint width, nuint height, nuint bitsPerComponent,
            nuint bitsPerPixel, nuint bytesPerRow, IntPtr colorSpace, uint bitmapInfo,
            IntPtr provider, IntPtr decode, [MarshalAs(UnmanagedType.I1)] bool interpolate,
            int intent);

        internal static bool IsAvailable => OperatingSystem.IsMacOS();

        internal static bool TryEncodeJpeg(byte[] rgb, int width, int height,
                                           out byte[] jpeg)
        {
            jpeg = null;
            if (!IsAvailable)
                return false;
            var input = GCHandle.Alloc(rgb, GCHandleType.Pinned);
            IntPtr provider = IntPtr.Zero, colorSpace = IntPtr.Zero, image = IntPtr.Zero;
            IntPtr data = IntPtr.Zero, type = IntPtr.Zero, destination = IntPtr.Zero;
            try
            {
                provider = CGDataProviderCreateWithData(IntPtr.Zero, input.AddrOfPinnedObject(),
                    rgb.Length, IntPtr.Zero);
                colorSpace = CGColorSpaceCreateDeviceRGB();
                if (provider == IntPtr.Zero || colorSpace == IntPtr.Zero)
                    throw new InvalidDataException("ImageIO could not create JPEG image data");
                image = CGImageCreate((nuint)width, (nuint)height, 8, 24,
                    (nuint)(width * 3), colorSpace, 0, provider, IntPtr.Zero, false, 0);
                data = CFDataCreateMutable(IntPtr.Zero, 0);
                type = CFStringCreateWithCString(IntPtr.Zero, "public.jpeg", 0x08000100);
                if (image == IntPtr.Zero || data == IntPtr.Zero || type == IntPtr.Zero)
                    throw new InvalidDataException("ImageIO could not initialize JPEG encoding");
                destination = CGImageDestinationCreateWithData(data, type, 1, IntPtr.Zero);
                if (destination == IntPtr.Zero)
                    throw new InvalidDataException("ImageIO could not create JPEG destination");
                CGImageDestinationAddImage(destination, image, IntPtr.Zero);
                if (!CGImageDestinationFinalize(destination))
                    throw new InvalidDataException("ImageIO could not encode the JPEG image");
                nint size = CFDataGetLength(data);
                if (size <= 0 || size > int.MaxValue)
                    throw new InvalidDataException("ImageIO returned an invalid JPEG size");
                jpeg = new byte[(int)size];
                Marshal.Copy(CFDataGetBytePtr(data), jpeg, 0, jpeg.Length);
                return true;
            }
            catch (InvalidDataException)
            {
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
            finally
            {
                if (destination != IntPtr.Zero) CFRelease(destination);
                if (type != IntPtr.Zero) CFRelease(type);
                if (data != IntPtr.Zero) CFRelease(data);
                if (image != IntPtr.Zero) CGImageRelease(image);
                if (colorSpace != IntPtr.Zero) CGColorSpaceRelease(colorSpace);
                if (provider != IntPtr.Zero) CGDataProviderRelease(provider);
                input.Free();
            }
        }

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
