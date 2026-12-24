using System;

namespace FuseOpen.Native.Fonts
{
    public class NativeException : Exception
    {
        internal NativeException(string msg, Exception innerException = null)
            : base(msg, innerException)
        {
        }
    }
}
