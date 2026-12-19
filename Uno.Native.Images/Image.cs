using System;
using System.IO;
using System.Runtime.InteropServices;
using Uno.Native.Internal;

namespace Uno.Native.Images
{
    public class Image : NativeObject
    {
        ImageInfo _info;
        byte[] _pixels;

        public int Width
        {
            get { return _info.Width; }
        }

        public int Height
        {
            get { return _info.Height; }
        }

        public PixelFormat PixelFormat
        {
            get { return _info.PixelFormat; }
        }

        public string Filename
        {
            get;
            private set;
        }

        public static bool IsBackendAvailable(ImageBackend backend)
        {
            switch (backend)
            {
                case ImageBackend.Auto: return true;
                case ImageBackend.ImageIO: return ImageIO.IsAvailable;
                case ImageBackend.LibJpegTurbo: return LibJpegTurbo.IsAvailable;
                case ImageBackend.LibPng: return LibPng.IsAvailable;
                case ImageBackend.Stb: return NativeLib.IsInitialized;
                case ImageBackend.Wic: return Wic.IsAvailable;
                default: throw new ArgumentOutOfRangeException(nameof(backend));
            }
        }

        bool TryLoadSystem(byte[] bytes, ImageBackend backend)
        {
            switch (backend)
            {
                case ImageBackend.Auto:
                    return Wic.TryDecode(bytes, out _info, out _pixels) ||
                           ImageIO.TryDecode(bytes, out _info, out _pixels) ||
                           LibPng.TryDecode(bytes, out _info, out _pixels) ||
                           LibJpegTurbo.TryDecode(bytes, out _info, out _pixels);
                case ImageBackend.LibPng:
                    if (!LibPng.IsAvailable)
                        throw new NotSupportedException("libpng is unavailable");
                    if (!LibPng.TryDecode(bytes, out _info, out _pixels))
                        throw new InvalidDataException("Data is not a PNG image");
                    return true;
                case ImageBackend.LibJpegTurbo:
                    if (!LibJpegTurbo.IsAvailable)
                        throw new NotSupportedException("libjpeg-turbo is unavailable");
                    if (!LibJpegTurbo.TryDecode(bytes, out _info, out _pixels))
                        throw new InvalidDataException("Data is not a JPEG image");
                    return true;
                case ImageBackend.Stb:
                    return false;
                case ImageBackend.ImageIO:
                    if (!ImageIO.IsAvailable)
                        throw new NotSupportedException("ImageIO is unavailable");
                    if (!ImageIO.TryDecode(bytes, out _info, out _pixels))
                        throw new InvalidDataException("Data is not a PNG or JPEG image");
                    return true;
                case ImageBackend.Wic:
                    if (!Wic.IsAvailable)
                        throw new NotSupportedException("WIC is unavailable");
                    if (!Wic.TryDecode(bytes, out _info, out _pixels))
                        throw new InvalidDataException("Data is not a PNG or JPEG image");
                    return true;
                default:
                    throw new ArgumentOutOfRangeException(nameof(backend));
            }
        }

        public Image(string filename, ImageBackend backend = ImageBackend.Auto) : base(false)
        {
            Filename = filename;
            if (TryLoadSystem(File.ReadAllBytes(filename), backend))
                return;
            CreateNativeHandle();
            CheckError(NativeLib.uLoadImage(Handle, filename, out _info));
        }

        public Image(string filename, byte[] bytes, ImageBackend backend = ImageBackend.Auto) : base(false)
        {
            Filename = filename;
            if (TryLoadSystem(bytes, backend))
                return;
            CreateNativeHandle();
            var ptr = GCHandle.Alloc(bytes, GCHandleType.Pinned);

            try
            {
                CheckError(NativeLib.uLoadImageFromMemory(Handle, filename, ptr.AddrOfPinnedObject(), bytes.Length, out _info));
            }
            finally
            {
                ptr.Free();
            }
        }

        public Image(string filename, Stream stream, ImageBackend backend = ImageBackend.Auto)
            : this(filename, stream.ReadAllBytes(), backend)
        {
        }

        public byte[] ReadData()
        {
            if (IsDisposed)
                throw new ObjectDisposedException(nameof(Image));
            if (_pixels != null)
                return (byte[])_pixels.Clone();

            int byteCount;
            CheckError(NativeLib.uImage_GetDataSize(Handle, out byteCount));

            var result = new byte[byteCount];
            CheckError(NativeLib.uImage_ReadData(Handle, result, result.Length));

            return result;
        }

        public void SaveAsPng(string filename)
        {
            using var output = File.Create(filename);
            PngWriter.Save(output, Width, Height, PixelFormat, ReadData());
        }
    }
}
