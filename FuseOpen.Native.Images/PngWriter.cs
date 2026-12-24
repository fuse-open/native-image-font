using System;
using System.IO;
using System.IO.Compression;

namespace FuseOpen.Native.Images
{
    public static class PngWriter
    {
        static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        static readonly byte[] Ihdr = { 73, 72, 68, 82 };
        static readonly byte[] Idat = { 73, 68, 65, 84 };
        static readonly byte[] Iend = { 73, 69, 78, 68 };
        static readonly uint[] CrcTable = CreateCrcTable();

        public static void Save(Stream output, int width, int height,
                                PixelFormat format, byte[] pixels)
        {
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(pixels);
            if (width <= 0)
                throw new ArgumentOutOfRangeException(nameof(width),
                    "PNG dimensions must be positive");
            if (height <= 0)
                throw new ArgumentOutOfRangeException(nameof(height),
                    "PNG dimensions must be positive");

            int channels;
            byte colorType;
            switch (format)
            {
                case PixelFormat.L8:
                    channels = 1; colorType = 0; break;
                case PixelFormat.LA88:
                    channels = 2; colorType = 4; break;
                case PixelFormat.RGB888:
                    channels = 3; colorType = 2; break;
                case PixelFormat.RGBA8888:
                    channels = 4; colorType = 6; break;
                default:
                    throw new NotSupportedException("PNG saving supports 8-bit L, LA, RGB, and RGBA pixels");
            }
            long required = checked((long)width * height * channels);
            if (required > int.MaxValue || pixels.Length != required)
                throw new ArgumentException("Pixel data size does not match the PNG dimensions and format",
                    nameof(pixels));

            var header = new byte[13];
            SetBigEndian(header, 0, (uint)width);
            SetBigEndian(header, 4, (uint)height);
            header[8] = 8; // bits per channel
            header[9] = colorType;

            using var compressed = new MemoryStream();
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
            {
                int stride = width * channels;
                for (int y = 0; y < height; y++)
                {
                    zlib.WriteByte(0); // PNG filter: None
                    zlib.Write(pixels, y * stride, stride);
                }
            }

            output.Write(Signature, 0, Signature.Length);
            WriteChunk(output, Ihdr, header);
            WriteChunk(output, Idat, compressed.ToArray());
            WriteChunk(output, Iend, Array.Empty<byte>());
        }

        static void WriteChunk(Stream output, byte[] type, byte[] data)
        {
            WriteBigEndian(output, (uint)data.Length);
            output.Write(type, 0, type.Length);
            output.Write(data, 0, data.Length);
            uint crc = UpdateCrc(0xffffffff, type);
            crc = UpdateCrc(crc, data);
            WriteBigEndian(output, ~crc);
        }

        static void WriteBigEndian(Stream output, uint value)
        {
            var bytes = new byte[4];
            SetBigEndian(bytes, 0, value);
            output.Write(bytes, 0, bytes.Length);
        }

        static void SetBigEndian(byte[] bytes, int offset, uint value)
        {
            bytes[offset] = (byte)(value >> 24);
            bytes[offset + 1] = (byte)(value >> 16);
            bytes[offset + 2] = (byte)(value >> 8);
            bytes[offset + 3] = (byte)value;
        }

        static uint[] CreateCrcTable()
        {
            var table = new uint[256];
            for (int i = 0; i < table.Length; i++)
            {
                uint value = (uint)i;
                for (int bit = 0; bit < 8; bit++)
                    value = (value & 1) != 0 ? 0xedb88320 ^ (value >> 1) : value >> 1;
                table[i] = value;
            }
            return table;
        }

        static uint UpdateCrc(uint crc, byte[] bytes)
        {
            foreach (byte value in bytes)
                crc = CrcTable[(int)((crc ^ value) & 0xff)] ^ (crc >> 8);
            return crc;
        }
    }
}
