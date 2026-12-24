#!/bin/sh
set -eu
cd "$(dirname "$0")"

if [ "$#" -eq 1 ] && [ "$1" = "--system" ]; then
    dotnet build FuseOpen.Native.slnx --configuration Release
    dotnet run --no-build --project FuseOpen.Native.Fonts.Tests --configuration Release
    dotnet run --no-build --project FuseOpen.Native.Images.Tests --configuration Release
    exit 0
fi

if [ "$#" -gt 1 ]; then
    echo "Usage: $0 [font-file|--system]" >&2
    exit 2
fi

./build.sh
native_dir="$(pwd)/build/native"

if [ "$#" -eq 1 ]; then
    dotnet run --no-build --project FuseOpen.Native.Fonts.Tests --configuration Release -- "$native_dir" "$1"
else
    dotnet run --no-build --project FuseOpen.Native.Fonts.Tests --configuration Release -- "$native_dir"
fi
dotnet run --no-build --project FuseOpen.Native.Images.Tests --configuration Release -- "$native_dir"
