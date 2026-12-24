using FuseOpen.Native.Internal;

namespace FuseOpen.Native.Fonts
{
    public static partial class NativeLib
    {
        internal static bool IsInitialized { get; private set; }

        public static void Initialize(string dllDir = null)
        {
            if (IsInitialized)
                return;
            LoadNativeBindings(NativeLoader.LoadLibrary(dllDir, "uNativeStbTrueType"));
            uInit();
            IsInitialized = true;
        }
    }
}
