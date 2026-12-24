using System.Runtime.InteropServices;

namespace FuseOpen.Native.Fonts
{
    [StructLayout(LayoutKind.Sequential)]
    struct FontKerningInfo
    {
        public float KerningX;
        public float KerningY;
    }
}