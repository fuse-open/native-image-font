using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace FuseOpen.Native.Internal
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
                if (string.IsNullOrEmpty(dir))
                    continue;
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
            try
            {
                // Resolve RID-specific native assets listed in the consuming app's deps.json.
                return NativeLibrary.Load(nativeName, typeof(NativeLoader).Assembly, null);
            }
            catch (Exception e)
            {
                error = e;
            }
            throw new DllNotFoundException("Could not load " + name + " from " +
                string.Join(", ", paths) + " or the application's native assets", error);
        }

        internal static T LoadFunction<T>(IntPtr dll, string name) where T : Delegate
        {
            if (!OperatingSystem.IsWindows() || IntPtr.Size != 4)
                name = name.Substring(1, name.IndexOf('@') - 1);
            return Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(dll, name));
        }
    }
}
