namespace Uno.Native.Images
{
    internal static class ImageData
    {
        internal static bool IsPngOrJpeg(byte[] data)
        {
            return data != null &&
                   ((data.Length >= 8 && data[0] == 137 && data[1] == 80 &&
                     data[2] == 78 && data[3] == 71 && data[4] == 13 &&
                     data[5] == 10 && data[6] == 26 && data[7] == 10) ||
                    (data.Length >= 3 && data[0] == 255 && data[1] == 216 &&
                     data[2] == 255));
        }
    }
}
