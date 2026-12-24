# .NET image and font libraries

[![NuGet packages](https://github.com/fuse-open/native-image-font/actions/workflows/nuget.yml/badge.svg)](https://github.com/fuse-open/native-image-font/actions/workflows/nuget.yml)

> Cross-platform .NET image and font libraries for Windows, macOS, and
> Linux, using native platform APIs with optional stb fallbacks.

`FuseOpen.Native.Images` decodes and saves PNG and JPEG files.
`FuseOpen.Native.Fonts` loads font faces and renders glyphs. Both are .NET 10
libraries used by the [Uno compiler](https://github.com/fuse-open/uno) and
generated Uno apps.

## Motivation

Avoid ImageSharp's annually renewed commercial licenses and dependencies
on `System.Drawing.Common` or `libgdiplus` found in other alternatives,
while supporting .NET 10 and ARM64 across multiple platforms.

See the [GitHub discussion](https://github.com/fuse-open/uno/pull/556#issuecomment-7833460231)
for details.

## Platform support

| Platform | Image decoding                                  | Fonts                        |
| -------- | ----------------------------------------------- | ---------------------------- |
| Windows  | WIC                                             | Bundled stb fallback         |
| macOS    | ImageIO; installed libpng or TurboJPEG          | CoreText; installed FreeType |
| Linux    | Installed libpng for PNG and TurboJPEG for JPEG | Installed FreeType           |

The stb fallbacks, `uNativeStbImage` and `uNativeStbTrueType`, work on all
three platforms. Other available system backends work without them.

On Windows, font loading requires the matching `FuseOpen.Native.Fonts.Stb.<rid>`
package. DirectWrite support (Windows 10 build 15063 or later) is under
development and may be included in a future release.

## PNG saving

PNG saving is available without a native library. Call
`image.SaveAsPng(path)` for a decoded image, or use `PngWriter.Save(...)`
to encode raw pixel buffers to a stream.

The writer supports 8-bit L, LA, RGB, and RGBA pixel data.

```csharp
using var output = File.Create("output.png");
PngWriter.Save(output, width, height, PixelFormat.RGBA8888, rgbaPixels);
```

PNG output preserves opacity for source images without an alpha channel.
Resized indexed PNG images are saved as truecolor, meeting the requirements
for opaque iOS icons.

## JPEG saving

JPEG encoding uses WIC on Windows, ImageIO on macOS, and an installed
TurboJPEG library on Linux. The bundled stb library provides a fallback.

Call `image.SaveAsJpeg(filename)` to save a decoded image, or use the
lower-level `JpegWriter.Save(stream, ...)` to encode raw pixel buffers.

## Image properties and resizing

- `Image.HasAlphaChannel` reflects the source file, even when a system
  decoder expands its pixels to RGBA.
- `Image.IsOpaque` checks the decoded alpha values.
- `Image.Resize(width, height)` returns a bicubic-resized image.

## Build and test

From this directory:

```sh
./test.sh
```

`test.sh` builds both native fallback libraries and the .NET solution,
then runs the font and image console tests with their bundled fixtures.
Each test forces every available system backend and its stb backend,
reporting unavailable system libraries as skipped.
The image test also saves PNGs from decoded images and raw L, LA, RGB,
and RGBA pixel buffers, then decodes them to check the result.

Pass a font path to test a different face:

```sh
./test.sh /path/to/font.ttf
```

To build and test using only system backends on macOS or Linux:

```sh
./test.sh --system
```

This builds only the .NET solution and runs both test projects without
loading either stb library. Windows font tests require the stb library.

For separate build and test steps:

```sh
./build.sh
dotnet run --no-build --project FuseOpen.Native.Fonts.Tests --configuration Release -- "$(pwd)/build/native"
dotnet run --no-build --project FuseOpen.Native.Images.Tests --configuration Release -- "$(pwd)/build/native"
```

The native CMake targets can also be built independently with
`cmake --build build/native --config Release --target uNativeStbImage` or
`cmake --build build/native --config Release --target uNativeStbTrueType`.

Applications can call `FuseOpen.Native.Fonts.NativeLib.Initialize(nativeDirectory)`
or `FuseOpen.Native.Images.NativeLib.Initialize(nativeDirectory)` to select
the matching native library. If it is next to the application, the directory
argument is optional.

`Image` and `FontFace` constructors accept optional `ImageBackend` and
`FontBackend` values to force a specific backend. The default is `Auto`.

## NuGet packages

The managed libraries are packaged as `FuseOpen.Native.Images` and
`FuseOpen.Native.Fonts`. Each stb fallback is distributed as a separate native
package for a runtime identifier (RID): `FuseOpen.Native.Images.Stb.<rid>` or
`FuseOpen.Native.Fonts.Stb.<rid>`.

The supported RIDs are `win-x64`, `win-arm64`, `osx-x64`, `osx-arm64`,
`linux-x64`, and `linux-arm64`.

Reference the managed package to use its API. Add the corresponding stb
package for each RID that requires the fallback. Windows fonts currently
require the stb package.

For example, a Linux x64 application using the image fallback references
`FuseOpen.Native.Images` and `FuseOpen.Native.Images.Stb.linux-x64`, then calls
`FuseOpen.Native.Images.NativeLib.Initialize()` before selecting
`ImageBackend.Stb`.

Applications targeting multiple RIDs can reference multiple native packages.
NuGet selects the appropriate native asset for each target RID. System
backends work without the stb packages.

Native libraries are packaged under `runtimes/<rid>/native/`.
`Initialize()` can load these NuGet assets or a library from an explicit
directory.

The [NuGet workflow](.github/workflows/nuget.yml) builds the two managed
libraries and twelve native packages. It runs manually and produces
downloadable package artifacts without publishing to nuget.org.

Packages can also be built and tested locally:

```sh
./pack.sh
```

## Versioning

All packages in a release share the version in [VERSION](VERSION).

Versioning starts at `2.0.0` to avoid conflicts with the legacy 1.x
Uno.Native libraries.

## License

See [LICENSE](LICENSE) for the project license. Third-party dependencies
retain their respective licenses.

