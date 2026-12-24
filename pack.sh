#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

version="$(< VERSION)"

case "$(uname -s):$(uname -m)" in
  Darwin:arm64)   rid=osx-arm64;   ext=dylib ;;
  Darwin:x86_64)  rid=osx-x64;     ext=dylib ;;
  Linux:aarch64)  rid=linux-arm64; ext=so ;;
  Linux:x86_64)   rid=linux-x64;   ext=so ;;
  *) echo "Unsupported host RID" >&2; exit 1 ;;
esac

./test.sh

out="$(pwd -P)/artifacts"
native_dir="$(pwd -P)/build/native"
mkdir -p "$out"

for component in Images Fonts; do
  library="uNativeStb$([[ "$component" == Images ]] && echo Image || echo TrueType)"
  native_path="$native_dir/lib$library.$ext"
  test -f "$native_path"

  dotnet pack "FuseOpen.Native.$component/FuseOpen.Native.$component.csproj" \
    -c Release -o "$out"

  dotnet pack packaging/NativePackage/NativePackage.csproj \
    -c Release \
    -p:NativeComponent="$component" \
    -p:NativeRuntimeIdentifier="$rid" \
    -p:NativeLibraryPath="$native_path" -o "$out"

  for package in \
    "$out/FuseOpen.Native.$component.$version.nupkg" \
    "$out/FuseOpen.Native.$component.Stb.$rid.$version.nupkg"
  do
    test -s "$package"
    unzip -tq "$package" >/dev/null
  done
done

consumer="$(mktemp -d)"
trap 'rm -rf "$consumer"' EXIT
export NUGET_PACKAGES="$consumer/packages"

cat >"$consumer/Smoke.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="FuseOpen.Native.Images" Version="$version" />
    <PackageReference Include="FuseOpen.Native.Fonts" Version="$version" />
    <PackageReference Include="FuseOpen.Native.Images.Stb.$rid" Version="$version" />
    <PackageReference Include="FuseOpen.Native.Fonts.Stb.$rid" Version="$version" />
  </ItemGroup>
</Project>
EOF

cat >"$consumer/Program.cs" <<'EOF'
using System;
using System.IO;

using FuseOpen.Native.Fonts;
using FuseOpen.Native.Images;

FuseOpen.Native.Fonts.NativeLib.Initialize();
FuseOpen.Native.Images.NativeLib.Initialize();

using var font = new FontFace(args[0], FontBackend.Stb);
var glyph = font.RenderGlyph(32, 'A', FontRenderMode.Normal);
if (glyph.Bitmap.Length == 0)
    throw new Exception("Packaged font library failed");

using var image = new Image(args[1], ImageBackend.Stb);
if (image.Width != 2 || image.Height != 1)
    throw new Exception("Packaged image library failed");

Console.WriteLine("Package smoke test passed");
EOF

dotnet restore "$consumer/Smoke.csproj" --source "$out"
dotnet run --no-restore --project "$consumer/Smoke.csproj" -c Release -- \
  "$(pwd -P)/FuseOpen.Native.Fonts.Tests/Assets/UnoTest.ttf" \
  "$(pwd -P)/FuseOpen.Native.Images.Tests/Assets/red-blue.png"

echo "Packages: $out"
