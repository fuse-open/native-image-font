add_library(uNativeStbImage SHARED Image.cpp)
target_compile_features(uNativeStbImage PRIVATE cxx_std_11)
target_include_directories(uNativeStbImage PRIVATE ../3rdparty/stb)
