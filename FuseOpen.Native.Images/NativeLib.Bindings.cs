using System;
using System.Runtime.InteropServices;
using static FuseOpen.Native.Internal.NativeLoader;

namespace FuseOpen.Native.Images
{
    public static partial class NativeLib
    {
        static void LoadNativeBindings(IntPtr dll)
        {
            uInit = LoadFunction<uInit_>(dll, "_uInit@0");
            uCreate = LoadFunction<uCreate_>(dll, "_uCreate@0");
            uRelease = LoadFunction<uRelease_>(dll, "_uRelease@4");
            uGetErrorString = LoadFunction<uGetErrorString_>(dll, "_uGetErrorString@4");
            uLoadImage = LoadFunction<uLoadImage_>(dll, "_uLoadImage@12");
            uLoadImageFromMemory = LoadFunction<uLoadImageFromMemory_>(dll, "_uLoadImageFromMemory@20");
            uImage_GetDataSize = LoadFunction<uImage_GetDataSize_>(dll, "_uImage_GetDataSize@8");
            uImage_ReadData = LoadFunction<uImage_ReadData_>(dll, "_uImage_ReadData@12");
            uEncodeJpeg = LoadFunction<uEncodeJpeg_>(dll, "_uEncodeJpeg@24");
            uFreeEncodedImage = LoadFunction<uFreeEncodedImage_>(dll, "_uFreeEncodedImage@4");
        }

        internal delegate void uInit_();
        internal static uInit_ uInit;

        internal delegate IntPtr uCreate_();
        internal static uCreate_ uCreate;

        internal delegate void uRelease_(IntPtr handle);
        internal static uRelease_ uRelease;

        internal delegate IntPtr uGetErrorString_(IntPtr handle);
        internal static uGetErrorString_ uGetErrorString;

        internal delegate int uLoadImage_(IntPtr handle, [MarshalAs(UnmanagedType.LPWStr)] string filename, out ImageInfo result);
        internal static uLoadImage_ uLoadImage;

        internal delegate int uLoadImageFromMemory_(IntPtr handle, [MarshalAs(UnmanagedType.LPWStr)] string filename, IntPtr data, int size, out ImageInfo result);
        internal static uLoadImageFromMemory_ uLoadImageFromMemory;

        internal delegate int uImage_GetDataSize_(IntPtr handle, out int byteCount);
        internal static uImage_GetDataSize_ uImage_GetDataSize;

        internal delegate int uImage_ReadData_(IntPtr handle, [MarshalAs(UnmanagedType.LPArray)] byte[] result, int byteCount);
        internal static uImage_ReadData_ uImage_ReadData;

        internal delegate int uEncodeJpeg_([MarshalAs(UnmanagedType.LPArray)] byte[] pixels,
            int width, int height, int quality, out IntPtr encoded, out int size);
        internal static uEncodeJpeg_ uEncodeJpeg;

        internal delegate void uFreeEncodedImage_(IntPtr encoded);
        internal static uFreeEncodedImage_ uFreeEncodedImage;
    }
}
