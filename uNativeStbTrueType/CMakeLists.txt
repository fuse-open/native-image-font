add_library(uNativeStbTrueType SHARED FontFace.cpp)
target_compile_features(uNativeStbTrueType PRIVATE cxx_std_11)
target_include_directories(uNativeStbTrueType PRIVATE ../3rdparty/stb)
