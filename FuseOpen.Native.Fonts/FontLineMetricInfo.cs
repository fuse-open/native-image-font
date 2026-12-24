using System.Runtime.InteropServices;

namespace FuseOpen.Native.Fonts
{
    [StructLayout(LayoutKind.Sequential)]
    struct FontLineMetricInfo
    {
        public float Ascender;
        public float Descender;
        public float LineHeight;
    }
}