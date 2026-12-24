using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FuseOpen.Native.Images
{
    // The TurboJPEG API is supplied by a system libjpeg-turbo installation.
    internal static class LibJpegTurbo
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr InitDecompress();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr InitCompress();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Compress(IntPtr handle, IntPtr pixels, int width, int pitch,
                              int height, int pixelFormat, out IntPtr jpeg,
                              out UIntPtr jpegSize, int subsampling, int quality, int flags);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void Free(IntPtr bytes);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int DecompressHeader(IntPtr handle, IntPtr jpeg, UIntPtr jpegSize,
                                      out int width, out int height, out int subsampling);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Decompress(IntPtr handle, IntPtr jpeg, UIntPtr jpegSize,
                                IntPtr pixels, int width, int pitch, int height,
                                int pixelFormat, int flags);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Destroy(IntPtr handle);

        sealed class Api
        {
            public InitDecompress Init;
            public DecompressHeader Header;
            public Decompress Decode;
            public Destroy Done;
            public InitCompress InitEncoder;
            public Compress Encode;
            public Free FreeBuffer;
        }

        static readonly Api Functions = OperatingSystem.IsMacOS() || OperatingSystem.IsLinux()
            ? Load() : null;

        internal static bool IsAvailable => Functions != null;

        static Api Load()
        {
            var names = OperatingSystem.IsLinux()
                ? new[] { "libturbojpeg.so.0", "libturbojpeg.so" }
                : new[] {
                "libturbojpeg.0.dylib", "libturbojpeg.dylib",
                "/opt/homebrew/opt/jpeg-turbo/lib/libturbojpeg.0.dylib",
                "/opt/homebrew/opt/jpeg-turbo/lib/libturbojpeg.dylib",
                "/usr/local/opt/jpeg-turbo/lib/libturbojpeg.0.dylib",
                "/usr/local/opt/jpeg-turbo/lib/libturbojpeg.dylib" };
            foreach (var name in names)
            {
                IntPtr library;
                if (!NativeLibrary.TryLoad(name, out library))
                    continue;

                IntPtr init, header, decode, done;
                if (NativeLibrary.TryGetExport(library, "tjInitDecompress", out init) &&
                    NativeLibrary.TryGetExport(library, "tjDecompressHeader2", out header) &&
                    NativeLibrary.TryGetExport(library, "tjDecompress2", out decode) &&
                    NativeLibrary.TryGetExport(library, "tjDestroy", out done))
                {
                    return new Api
                    {
                        Init = Marshal.GetDelegateForFunctionPointer<InitDecompress>(init),
                        Header = Marshal.GetDelegateForFunctionPointer<DecompressHeader>(header),
                        Decode = Marshal.GetDelegateForFunctionPointer<Decompress>(decode),
                        Done = Marshal.GetDelegateForFunctionPointer<Destroy>(done),
                        InitEncoder = NativeLibrary.TryGetExport(library, "tjInitCompress", out var initEncoder)
                            ? Marshal.GetDelegateForFunctionPointer<InitCompress>(initEncoder) : null,
                        Encode = NativeLibrary.TryGetExport(library, "tjCompress2", out var encode)
                            ? Marshal.GetDelegateForFunctionPointer<Compress>(encode) : null,
                        FreeBuffer = NativeLibrary.TryGetExport(library, "tjFree", out var freeBuffer)
                            ? Marshal.GetDelegateForFunctionPointer<Free>(freeBuffer) : null
                    };
                }
                NativeLibrary.Free(library);
            }
            return null;
        }

        internal static bool TryEncode(byte[] rgb, int width, int height, int quality,
                                       out byte[] jpeg)
        {
            jpeg = null;
            if (Functions?.InitEncoder == null || Functions.Encode == null ||
                Functions.FreeBuffer == null)
                return false;
            var handle = Functions.InitEncoder();
            if (handle == IntPtr.Zero)
                return false;
            var input = GCHandle.Alloc(rgb, GCHandleType.Pinned);
            IntPtr encoded = IntPtr.Zero;
            try
            {
                if (Functions.Encode(handle, input.AddrOfPinnedObject(), width, 0, height,
                    0, out encoded, out var size, 2, quality, 0) != 0 ||
                    size.ToUInt64() > int.MaxValue)
                    return false;
                jpeg = new byte[(int)size.ToUInt64()];
                Marshal.Copy(encoded, jpeg, 0, jpeg.Length);
                return true;
            }
            finally
            {
                if (encoded != IntPtr.Zero) Functions.FreeBuffer(encoded);
                input.Free();
                Functions.Done(handle);
            }
        }

        internal static bool TryDecode(byte[] data, out ImageInfo info, out byte[] pixels)
        {
            info = default;
            pixels = null;
            if (Functions == null || data == null || data.Length < 3 ||
                data[0] != 0xff || data[1] != 0xd8 || data[2] != 0xff)
                return false;

            var handle = Functions.Init();
            if (handle == IntPtr.Zero)
                throw new InvalidDataException("libjpeg-turbo could not initialize");

            var input = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                int width, height, subsampling;
                var inputSize = new UIntPtr((uint)data.Length);
                if (Functions.Header(handle, input.AddrOfPinnedObject(), inputSize,
                                     out width, out height, out subsampling) != 0)
                    throw new InvalidDataException("libjpeg-turbo could not read the JPEG header");
                var length = (long)width * height * 4;
                if (width <= 0 || height <= 0 || length > int.MaxValue)
                    throw new InvalidDataException("JPEG dimensions are invalid or too large");

                pixels = new byte[(int)length];
                var output = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                try
                {
                    if (Functions.Decode(handle, input.AddrOfPinnedObject(), inputSize,
                                         output.AddrOfPinnedObject(), width, 0, height,
                                         7, 0) != 0) // TJPF_RGBA
                        throw new InvalidDataException("libjpeg-turbo could not decode the JPEG pixels");
                }
                finally
                {
                    output.Free();
                }

                info = new ImageInfo
                {
                    Width = width,
                    Height = height,
                    PixelFormat = PixelFormat.RGBA8888
                };
                return true;
            }
            finally
            {
                input.Free();
                Functions.Done(handle);
            }
        }
    }
}
