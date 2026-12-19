cmake_minimum_required(VERSION 3.10)
project(native-image-font LANGUAGES CXX)

set(CMAKE_LIBRARY_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}")
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}")

add_subdirectory(uNativeStbImage)
add_subdirectory(uNativeStbTrueType)
