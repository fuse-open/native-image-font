using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Uno.Native.Internal
{
    internal static class NativeLoader
    {
        internal static IntPtr LoadLibrary(string dllDir, string nativeName)
        {
            var name = OperatingSystem.IsWindows() ? nativeName + ".dll"
                : OperatingSystem.IsMacOS() ? "lib" + nativeName + ".dylib"
                : "lib" + nativeName + ".so";
            var paths = dllDir == null
                ? new[] { AppContext.BaseDirectory, Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) }
                : new[] { Path.GetFullPath(dllDir),
                          Path.Combine(Path.GetFullPath(dllDir), "Release"),
                          AppContext.BaseDirectory };
            Exception error = null;
            foreach (var dir in paths)
            {
                var filename = Path.Combine(dir, name);
                if (!File.Exists(filename))
                    continue;
                try
                {
                    return NativeLibrary.Load(filename);
                }
                catch (Exception e)
                {
                    error = e;
                }
            }
            throw new DllNotFoundException("Could not load " + name + " from " +
                string.Join(", ", paths), error);
        }

        internal static T LoadFunction<T>(IntPtr dll, string name) where T : Delegate
        {
            if (!OperatingSystem.IsWindows() || IntPtr.Size != 4)
                name = name.Substring(1, name.IndexOf('@') - 1);
            return Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(dll, name));
        }
    }
}
