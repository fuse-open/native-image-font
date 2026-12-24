using System;
using System.IO;
using System.Runtime.InteropServices;
using FuseOpen.Native.Internal;

namespace FuseOpen.Native.Images
{
    public class Image : NativeObject
    {
        ImageInfo _info;
        byte[] _pixels;
        bool _hasAlphaChannel;
        bool _indexedPng;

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

        public bool HasAlphaChannel => _hasAlphaChannel;

        public bool IsOpaque
        {
            get
            {
                if (IsDisposed)
                    throw new ObjectDisposedException(nameof(Image));
                if (!_hasAlphaChannel)
                    return true;
                int channels = (int)PixelFormat;
                if (channels != 2 && channels != 4)
                    return true;
                var pixels = ReadData();
                for (int i = channels - 1; i < pixels.Length; i += channels)
                    if (pixels[i] != 255)
                        return false;
                return true;
            }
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
            var bytes = File.ReadAllBytes(filename);
            if (TryLoadSystem(bytes, backend))
            {
                SetSourceFormat(bytes);
                return;
            }
            CreateNativeHandle();
            CheckError(NativeLib.uLoadImage(Handle, filename, out _info));
            SetSourceFormat(bytes);
        }

        public Image(string filename, byte[] bytes, ImageBackend backend = ImageBackend.Auto) : base(false)
        {
            Filename = filename;
            if (TryLoadSystem(bytes, backend))
            {
                SetSourceFormat(bytes);
                return;
            }
            CreateNativeHandle();
            var ptr = GCHandle.Alloc(bytes, GCHandleType.Pinned);

            try
            {
                CheckError(NativeLib.uLoadImageFromMemory(Handle, filename, ptr.AddrOfPinnedObject(), bytes.Length, out _info));
                SetSourceFormat(bytes);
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

        Image(int width, int height, PixelFormat format, byte[] pixels,
              bool hasAlphaChannel, bool indexedPng) : base(false)
        {
            _info = new ImageInfo { Width = width, Height = height, PixelFormat = format };
            _pixels = pixels;
            _hasAlphaChannel = hasAlphaChannel;
            _indexedPng = indexedPng;
        }

        void SetSourceFormat(byte[] bytes)
        {
            _hasAlphaChannel = ImageData.HasAlphaChannel(bytes, PixelFormat);
            _indexedPng = ImageData.IsIndexedPng(bytes);
        }

        public Image Resize(int width, int height)
        {
            if (IsDisposed)
                throw new ObjectDisposedException(nameof(Image));
            var pixels = ImageResizer.Resize(ReadData(), Width, Height, PixelFormat,
                                             width, height);
            return new Image(width, height, PixelFormat, pixels,
                             _hasAlphaChannel, _indexedPng);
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

        public void Save(string filename)
        {
            ArgumentNullException.ThrowIfNull(filename);
            using var output = File.Create(filename);
            Save(output, Path.GetExtension(filename));
        }

        public void Save(Stream output, string extension)
        {
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(extension);
            switch (extension.TrimStart('.').ToLowerInvariant())
            {
                case "":
                case "png":
                    SaveAsPng(output);
                    return;
                case "jpg":
                case "jpeg":
                    SaveAsJpeg(output);
                    return;
                default:
                    throw new NotSupportedException("Image encoding is unavailable for " + extension);
            }
        }

        public void SaveAsPng(string filename)
        {
            using var output = File.Create(filename);
            SaveAsPng(output);
        }

        public void SaveAsPng(Stream output)
        {
            if (IsDisposed)
                throw new ObjectDisposedException(nameof(Image));
            var pixels = ReadData();
            var format = PixelFormat;
            // A palette icon must be written as truecolor after resizing. Also keep
            // opaque source images free of an alpha channel after system decoding.
            if (!_hasAlphaChannel || (_indexedPng && IsOpaque))
                ImageResizer.DropAlpha(ref pixels, ref format);
            PngWriter.Save(output, Width, Height, format, pixels);
        }

        public void SaveAsJpeg(string filename)
        {
            ArgumentNullException.ThrowIfNull(filename);
            using var output = File.Create(filename);
            SaveAsJpeg(output);
        }

        public void SaveAsJpeg(Stream output)
        {
            if (IsDisposed)
                throw new ObjectDisposedException(nameof(Image));
            JpegWriter.Save(output, Width, Height, PixelFormat, ReadData());
        }
    }
}
