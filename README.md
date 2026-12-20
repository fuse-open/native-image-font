# .NET image and font libraries

> Cross-platform .NET image and font libraries for Windows, macOS, and
> Linux, using native platform APIs with optional stb fallbacks.

`Uno.Native.Images` decodes and saves PNG and JPEG files.
`Uno.Native.Fonts` loads font faces and renders glyphs. Both are .NET 10
libraries used by the [Uno compiler](https://github.com/fuse-open/uno) and
generated Uno apps.

| Platform | Image decoding                                  | Fonts                            |
| -------- | ----------------------------------------------- | -------------------------------- |
| Windows  | WIC                                             | Bundled stb fallback             |
| macOS    | ImageIO; installed libpng or TurboJPEG          | CoreText; installed FreeType     |
| Linux    | Installed libpng for PNG and TurboJPEG for JPEG | Installed FreeType               |

The stb fallbacks, `uNativeStbImage` and `uNativeStbTrueType`, work on all
three platforms.

On Windows, font loading requires the matching `Uno.Native.Fonts.Stb.<rid>`
package. DirectWrite support (Windows 10 build 15063 or later) is under
development and may be included in a future release.

Other available system backends work without the stb libraries.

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
dotnet run --no-build --project Uno.Native.Fonts.Tests --configuration Release -- "$(pwd)/build/native"
dotnet run --no-build --project Uno.Native.Images.Tests --configuration Release -- "$(pwd)/build/native"
```

The native CMake targets can also be built independently with
`cmake --build build/native --config Release --target uNativeStbImage` or
`cmake --build build/native --config Release --target uNativeStbTrueType`.

Applications can call `Uno.Native.Fonts.NativeLib.Initialize(nativeDirectory)`
or `Uno.Native.Images.NativeLib.Initialize(nativeDirectory)` to select
the matching native library. If it is next to the application, the directory
argument is optional.

`Image` and `FontFace` constructors accept optional `ImageBackend` and
`FontBackend` values to force a specific backend. The default is `Auto`.
