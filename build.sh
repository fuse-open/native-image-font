#!/bin/sh
set -eu
cd "$(dirname "$0")"

cmake -S . -B build/native
cmake --build build/native --config Release
dotnet build Uno.Native.slnx --configuration Release
