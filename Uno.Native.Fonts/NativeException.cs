using System;

namespace Uno.Native.Fonts
{
    public class NativeException : Exception
    {
        internal NativeException(string msg, Exception innerException = null)
            : base(msg, innerException)
        {
        }
    }
}
