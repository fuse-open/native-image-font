using System.IO;

namespace FuseOpen.Native.Internal
{
    static class IOHelper
    {
        public static byte[] ReadAllBytes(this Stream stream)
        {
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
    }
}
