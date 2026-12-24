using System.Runtime.InteropServices;

namespace FuseOpen.Native.Images
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct ImageInfo
    {
        public int Width;
        public int Height;
        [MarshalAs(UnmanagedType.I4)]
        public PixelFormat PixelFormat;
    }
}
