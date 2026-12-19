using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Uno.Native.Images
{
    internal static class Wic
    {
        static readonly Guid FactoryClass = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
        static readonly Guid FactoryInterface = new Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
        static readonly Guid RgbaFormat = new Guid("f5c7ad2d-6a8d-43dd-a7a8-a29935261ae9");

        [DllImport("ole32.dll")]
        static extern int CoInitializeEx(IntPtr reserved, uint concurrency);

        [DllImport("ole32.dll")]
        static extern void CoUninitialize();

        [DllImport("ole32.dll")]
        static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context,
            ref Guid iid, out IntPtr instance);

        [DllImport("shlwapi.dll")]
        static extern IntPtr SHCreateMemStream(IntPtr initial, uint size);

        [DllImport("windowscodecs.dll")]
        static extern int WICConvertBitmapSource(ref Guid pixelFormat, IntPtr source,
            out IntPtr converted);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateDecoderFromStream(IntPtr factory, IntPtr stream, IntPtr vendor,
            uint metadataOptions, out IntPtr decoder);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetFrame(IntPtr decoder, uint index, out IntPtr frame);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetSize(IntPtr bitmap, out uint width, out uint height);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CopyPixels(IntPtr bitmap, IntPtr rect, uint stride, uint bufferSize,
            IntPtr buffer);

        static T Method<T>(IntPtr instance, int slot) where T : Delegate
        {
            var vtable = Marshal.ReadIntPtr(instance);
            return Marshal.GetDelegateForFunctionPointer<T>(
                Marshal.ReadIntPtr(vtable, slot * IntPtr.Size));
        }

        internal static bool IsAvailable => OperatingSystem.IsWindows();

        internal static bool TryDecode(byte[] data, out ImageInfo info, out byte[] pixels)
        {
            info = default;
            pixels = null;
            if (!IsAvailable || !ImageData.IsPngOrJpeg(data))
                return false;

            // A changed apartment mode still permits COM calls on this thread.
            int initialized = CoInitializeEx(IntPtr.Zero, 0);
            if (initialized < 0 && initialized != unchecked((int)0x80010106))
                Marshal.ThrowExceptionForHR(initialized);

            IntPtr factory = IntPtr.Zero, stream = IntPtr.Zero;
            IntPtr decoder = IntPtr.Zero, frame = IntPtr.Zero, converted = IntPtr.Zero;
            var input = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var clsid = FactoryClass;
                var iid = FactoryInterface;
                Marshal.ThrowExceptionForHR(CoCreateInstance(ref clsid, IntPtr.Zero, 1,
                    ref iid, out factory));
                stream = SHCreateMemStream(input.AddrOfPinnedObject(), (uint)data.Length);
                if (stream == IntPtr.Zero)
                    throw new InvalidDataException("WIC could not create an image stream");

                Marshal.ThrowExceptionForHR(Method<CreateDecoderFromStream>(factory, 4)(
                    factory, stream, IntPtr.Zero, 0, out decoder));
                Marshal.ThrowExceptionForHR(Method<GetFrame>(decoder, 13)(decoder, 0, out frame));
                Marshal.ThrowExceptionForHR(Method<GetSize>(frame, 3)(frame,
                    out uint width, out uint height));
                ulong length = (ulong)width * height * 4;
                if (width == 0 || height == 0 || length > int.MaxValue)
                    throw new InvalidDataException("Image dimensions are invalid or too large");

                var rgba = RgbaFormat;
                Marshal.ThrowExceptionForHR(WICConvertBitmapSource(ref rgba, frame, out converted));
                pixels = new byte[(int)length];
                var output = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                try
                {
                    Marshal.ThrowExceptionForHR(Method<CopyPixels>(converted, 7)(converted,
                        IntPtr.Zero, width * 4, (uint)length, output.AddrOfPinnedObject()));
                }
                finally
                {
                    output.Free();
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
                if (converted != IntPtr.Zero) Marshal.Release(converted);
                if (frame != IntPtr.Zero) Marshal.Release(frame);
                if (decoder != IntPtr.Zero) Marshal.Release(decoder);
                if (stream != IntPtr.Zero) Marshal.Release(stream);
                if (factory != IntPtr.Zero) Marshal.Release(factory);
                input.Free();
                if (initialized >= 0) CoUninitialize();
            }
        }
    }
}
