namespace FuseOpen.Native.Images
{
    internal static class ImageData
    {
        internal static bool HasAlphaChannel(byte[] data, PixelFormat decodedFormat)
        {
            // System decoders normalize PNG and JPEG to RGBA, losing the source layout.
            if (data != null && data.Length >= 26 && IsPng(data))
            {
                byte colorType = data[25];
                if (colorType == 4 || colorType == 6)
                    return true;
                if (colorType == 3 || colorType == 0 || colorType == 2)
                {
                    // A tRNS chunk adds transparency to palette, gray, or RGB PNGs.
                    for (int offset = 8; offset <= data.Length - 12;)
                    {
                        uint length = ((uint)data[offset] << 24) |
                                      ((uint)data[offset + 1] << 16) |
                                      ((uint)data[offset + 2] << 8) | data[offset + 3];
                        if (length > data.Length - offset - 12)
                            break;
                        if (data[offset + 4] == 't' && data[offset + 5] == 'R' &&
                            data[offset + 6] == 'N' && data[offset + 7] == 'S')
                            return true;
                        if (data[offset + 4] == 'I' && data[offset + 5] == 'D' &&
                            data[offset + 6] == 'A' && data[offset + 7] == 'T')
                            break;
                        offset += (int)length + 12;
                    }
                    return false;
                }
            }
            if (data != null && data.Length >= 3 && data[0] == 255 &&
                data[1] == 216 && data[2] == 255)
                return false;
            return decodedFormat == PixelFormat.LA88 ||
                   decodedFormat == PixelFormat.RGBA8888;
        }

        internal static bool IsIndexedPng(byte[] data)
        {
            return data != null && data.Length >= 26 && IsPng(data) && data[25] == 3;
        }

        static bool IsPng(byte[] data)
        {
            return data[0] == 137 && data[1] == 80 && data[2] == 78 &&
                   data[3] == 71 && data[4] == 13 && data[5] == 10 &&
                   data[6] == 26 && data[7] == 10;
        }

        internal static bool IsPngOrJpeg(byte[] data)
        {
            return data != null &&
                   ((data.Length >= 8 && IsPng(data)) ||
                    (data.Length >= 3 && data[0] == 255 && data[1] == 216 &&
                     data[2] == 255));
        }
    }
}
