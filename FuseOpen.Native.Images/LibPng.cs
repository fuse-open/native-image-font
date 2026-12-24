using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FuseOpen.Native.Images
{
    // libpng's simplified API keeps the input buffer alive until finish_read.
    internal static class LibPng
    {
        [StructLayout(LayoutKind.Sequential)]
        unsafe struct PngImage
        {
            public IntPtr Opaque;
            public uint Version;
            public uint Width;
            public uint Height;
            public uint Format;
            public uint Flags;
            public uint ColormapEntries;
            public uint WarningOrError;
            public fixed byte Message[64];
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int BeginRead(ref PngImage image, IntPtr data, UIntPtr size);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int FinishRead(ref PngImage image, IntPtr background, IntPtr pixels,
                                int rowStride, IntPtr colormap);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void FreeImage(ref PngImage image);

        sealed class Api
        {
            public BeginRead Begin;
            public FinishRead Finish;
            public FreeImage Free;
        }

        static readonly Api Functions = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
            ? Load() : null;

        internal static bool IsAvailable => Functions != null;

        static Api Load()
        {
            var names = OperatingSystem.IsMacOS()
                ? new[] { "libpng16.16.dylib", "libpng16.dylib", "libpng.dylib",
                          "/opt/homebrew/lib/libpng16.16.dylib",
                          "/opt/homebrew/lib/libpng16.dylib",
                          "/opt/homebrew/opt/libpng/lib/libpng16.16.dylib",
                          "/usr/local/lib/libpng16.16.dylib",
                          "/usr/local/lib/libpng16.dylib",
                          "/usr/local/opt/libpng/lib/libpng16.16.dylib" }
                : new[] { "libpng16.so.16", "libpng16.so", "libpng.so.16", "libpng.so" };
            foreach (var name in names)
            {
                IntPtr library;
                if (!NativeLibrary.TryLoad(name, out library))
                    continue;

                IntPtr begin, finish, free;
                if (NativeLibrary.TryGetExport(library, "png_image_begin_read_from_memory", out begin) &&
                    NativeLibrary.TryGetExport(library, "png_image_finish_read", out finish) &&
                    NativeLibrary.TryGetExport(library, "png_image_free", out free))
                {
                    return new Api
                    {
                        Begin = Marshal.GetDelegateForFunctionPointer<BeginRead>(begin),
                        Finish = Marshal.GetDelegateForFunctionPointer<FinishRead>(finish),
                        Free = Marshal.GetDelegateForFunctionPointer<FreeImage>(free)
                    };
                }
                NativeLibrary.Free(library);
            }
            return null;
        }

        internal static bool TryDecode(byte[] data, out ImageInfo info, out byte[] pixels)
        {
            info = default;
            pixels = null;
            if (Functions == null || data == null || data.Length < 8 ||
                data[0] != 137 || data[1] != 80 || data[2] != 78 || data[3] != 71 ||
                data[4] != 13 || data[5] != 10 || data[6] != 26 || data[7] != 10)
                return false;

            var image = new PngImage { Version = 1 };
            var input = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                if (Functions.Begin(ref image, input.AddrOfPinnedObject(), new UIntPtr((uint)data.Length)) == 0)
                    throw new InvalidDataException("libpng could not read the PNG header");
                var length = (ulong)image.Width * image.Height * 4;
                if (image.Width == 0 || image.Height == 0 || length > int.MaxValue)
                    throw new InvalidDataException("PNG dimensions are invalid or too large");

                image.Format = 3; // PNG_FORMAT_RGBA
                pixels = new byte[(int)length];
                var output = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                try
                {
                    if (Functions.Finish(ref image, IntPtr.Zero, output.AddrOfPinnedObject(), 0,
                                         IntPtr.Zero) == 0)
                        throw new InvalidDataException("libpng could not decode the PNG pixels");
                }
                finally
                {
                    output.Free();
                }

                info = new ImageInfo
                {
                    Width = (int)image.Width,
                    Height = (int)image.Height,
                    PixelFormat = PixelFormat.RGBA8888
                };
                return true;
            }
            finally
            {
                Functions.Free(ref image);
                input.Free();
            }
        }
    }
}
