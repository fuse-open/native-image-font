using System;

namespace FuseOpen.Native.Images
{
    public class NativeException : Exception
    {
        internal NativeException(string msg, Exception innerException = null)
            : base(msg, innerException)
        {
        }
    }
}
