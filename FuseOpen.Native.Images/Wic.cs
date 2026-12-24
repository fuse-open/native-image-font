using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FuseOpen.Native.Images
{
    internal static class Wic
    {
        static readonly Guid FactoryClass = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
        static readonly Guid FactoryInterface = new Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
        static readonly Guid RgbaFormat = new Guid("f5c7ad2d-6a8d-43dd-a7a8-a29935261ae9");
        static readonly Guid JpegContainer = new Guid("19e4a5aa-5662-4fc5-a0c0-1758028e1057");
        static readonly Guid RgbFormat = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90d");
        static readonly Guid BgrFormat = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90c");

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

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateEncoder(IntPtr factory, ref Guid container, IntPtr vendor,
                                   out IntPtr encoder);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int InitializeEncoder(IntPtr encoder, IntPtr stream, uint cacheOption);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateNewFrame(IntPtr encoder, out IntPtr frame, out IntPtr options);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int InitializeFrame(IntPtr frame, IntPtr options);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int SetSize(IntPtr frame, uint width, uint height);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int SetPixelFormat(IntPtr frame, ref Guid format);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int WritePixels(IntPtr frame, uint lines, uint stride, uint size, IntPtr pixels);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int Commit(IntPtr instance);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int Seek(IntPtr stream, long offset, uint origin, out ulong position);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int Read(IntPtr stream, IntPtr buffer, uint count, out uint read);

        static T Method<T>(IntPtr instance, int slot) where T : Delegate
        {
            var vtable = Marshal.ReadIntPtr(instance);
            return Marshal.GetDelegateForFunctionPointer<T>(
                Marshal.ReadIntPtr(vtable, slot * IntPtr.Size));
        }

        internal static bool IsAvailable => OperatingSystem.IsWindows();

        internal static bool TryEncodeJpeg(byte[] rgb, int width, int height,
                                           out byte[] jpeg)
        {
            jpeg = null;
            if (!IsAvailable)
                return false;
            int initialized = CoInitializeEx(IntPtr.Zero, 0);
            if (initialized < 0 && initialized != unchecked((int)0x80010106))
                Marshal.ThrowExceptionForHR(initialized);
            IntPtr factory = IntPtr.Zero, stream = IntPtr.Zero;
            IntPtr encoder = IntPtr.Zero, frame = IntPtr.Zero, options = IntPtr.Zero;
            try
            {
                var clsid = FactoryClass;
                var iid = FactoryInterface;
                Marshal.ThrowExceptionForHR(CoCreateInstance(ref clsid, IntPtr.Zero, 1,
                    ref iid, out factory));
                stream = SHCreateMemStream(IntPtr.Zero, 0);
                if (stream == IntPtr.Zero)
                    throw new InvalidDataException("WIC could not create an output stream");
                var container = JpegContainer;
                Marshal.ThrowExceptionForHR(Method<CreateEncoder>(factory, 8)(
                    factory, ref container, IntPtr.Zero, out encoder));
                Marshal.ThrowExceptionForHR(Method<InitializeEncoder>(encoder, 3)(
                    encoder, stream, 0));
                Marshal.ThrowExceptionForHR(Method<CreateNewFrame>(encoder, 10)(
                    encoder, out frame, out options));
                Marshal.ThrowExceptionForHR(Method<InitializeFrame>(frame, 3)(
                    frame, options));
                Marshal.ThrowExceptionForHR(Method<SetSize>(frame, 4)(
                    frame, (uint)width, (uint)height));
                var format = RgbFormat;
                Marshal.ThrowExceptionForHR(Method<SetPixelFormat>(frame, 6)(frame, ref format));
                byte[] input;
                if (format == RgbFormat)
                    input = rgb;
                else if (format == BgrFormat)
                {
                    input = (byte[])rgb.Clone();
                    for (int i = 0; i < input.Length; i += 3)
                        (input[i], input[i + 2]) = (input[i + 2], input[i]);
                }
                else
                    throw new NotSupportedException("WIC JPEG encoder requires an unsupported pixel format");
                var pinned = GCHandle.Alloc(input, GCHandleType.Pinned);
                try
                {
                    Marshal.ThrowExceptionForHR(Method<WritePixels>(frame, 10)(frame,
                        (uint)height, (uint)(width * 3), (uint)input.Length,
                        pinned.AddrOfPinnedObject()));
                }
                finally { pinned.Free(); }
                Marshal.ThrowExceptionForHR(Method<Commit>(frame, 12)(frame));
                Marshal.ThrowExceptionForHR(Method<Commit>(encoder, 11)(encoder));
                Marshal.ThrowExceptionForHR(Method<Seek>(stream, 5)(stream, 0, 2,
                    out ulong length));
                if (length == 0 || length > int.MaxValue)
                    throw new InvalidDataException("WIC returned an invalid JPEG size");
                Marshal.ThrowExceptionForHR(Method<Seek>(stream, 5)(stream, 0, 0,
                    out _));
                jpeg = new byte[(int)length];
                var output = GCHandle.Alloc(jpeg, GCHandleType.Pinned);
                try
                {
                    Marshal.ThrowExceptionForHR(Method<Read>(stream, 3)(stream,
                        output.AddrOfPinnedObject(), (uint)jpeg.Length, out uint count));
                    if (count != jpeg.Length)
                        throw new InvalidDataException("WIC returned an incomplete JPEG");
                }
                finally { output.Free(); }
                return true;
            }
            catch (COMException)
            {
                return false;
            }
            catch (InvalidDataException)
            {
                return false;
            }
            catch (NotSupportedException)
            {
                return false;
            }
            finally
            {
                if (options != IntPtr.Zero) Marshal.Release(options);
                if (frame != IntPtr.Zero) Marshal.Release(frame);
                if (encoder != IntPtr.Zero) Marshal.Release(encoder);
                if (stream != IntPtr.Zero) Marshal.Release(stream);
                if (factory != IntPtr.Zero) Marshal.Release(factory);
                if (initialized >= 0) CoUninitialize();
            }
        }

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
