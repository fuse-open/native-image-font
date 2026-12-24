#include <cstdint>
#include <cstdio>
#include <cstring>
#include <cstdlib>
#include <exception>
#include <limits>
#include <memory>
#include <stdexcept>
#include <string>
#include <vector>

#define STB_IMAGE_IMPLEMENTATION
#include "stb_image.h"
#define STB_IMAGE_WRITE_IMPLEMENTATION
#include "stb_image_write.h"

#ifdef _WIN32
#define EXPORT extern "C" __declspec(dllexport)
#define STDCALL __stdcall
#else
#define EXPORT extern "C" __attribute__((visibility("default")))
#define STDCALL
#endif

struct uImageObject
{
    std::u16string Error;
    std::vector<unsigned char> Pixels;
    int Width = 0;
    int Height = 0;
    int Components = 0;
};

static void set_error(uImageObject* obj, const char* message)
{
    obj->Error.clear();
    for (const unsigned char* p = reinterpret_cast<const unsigned char*>(message); *p; ++p)
        obj->Error.push_back(static_cast<char16_t>(*p));
}

static int fail(uImageObject* obj, const char* message)
{
    set_error(obj, message);
    return -1;
}

EXPORT void STDCALL uInit() {}

EXPORT uImageObject* STDCALL uCreate()
{
    try { return new uImageObject(); }
    catch (...) { return NULL; }
}

EXPORT void STDCALL uRelease(uImageObject* obj)
{
    delete obj;
}

EXPORT const char16_t* STDCALL uGetErrorString(uImageObject* obj)
{
    return obj ? obj->Error.c_str() : u"Invalid image object";
}

static void jpeg_output(void* context, void* data, int size)
{
    auto& bytes = *static_cast<std::vector<unsigned char>*>(context);
    auto* first = static_cast<unsigned char*>(data);
    bytes.insert(bytes.end(), first, first + size);
}

EXPORT int STDCALL uEncodeJpeg(const unsigned char* pixels, int width, int height,
                               int quality, unsigned char** encoded, int* size)
{
    if (!encoded || !size)
        return -1;
    *encoded = NULL;
    *size = 0;
    if (!pixels || width <= 0 || height <= 0 || quality < 1 || quality > 100)
        return -1;
    try
    {
        std::vector<unsigned char> bytes;
        if (!stbi_write_jpg_to_func(jpeg_output, &bytes, width, height, 3, pixels, quality) ||
            bytes.empty() || bytes.size() > static_cast<size_t>(std::numeric_limits<int>::max()))
            return -1;
        auto* result = static_cast<unsigned char*>(std::malloc(bytes.size()));
        if (!result)
            return -1;
        std::memcpy(result, bytes.data(), bytes.size());
        *encoded = result;
        *size = static_cast<int>(bytes.size());
        return 0;
    }
    catch (...)
    {
        return -1;
    }
}

EXPORT void STDCALL uFreeEncodedImage(unsigned char* bytes)
{
    std::free(bytes);
}

static FILE* open_utf16_file(const char16_t* filename)
{
    // C# passes UTF-16 on all platforms. Convert to UTF-8 for POSIX paths.
    FILE* file = NULL;
#ifdef _WIN32
    static_assert(sizeof(wchar_t) == sizeof(char16_t), "Windows paths require 16-bit wchar_t");
    file = _wfopen(reinterpret_cast<const wchar_t*>(filename), L"rb");
#else
    std::string path;
    for (const char16_t* p = filename; *p; ++p)
    {
        uint32_t codepoint = *p;
        if (codepoint >= 0xD800 && codepoint <= 0xDBFF)
        {
            const uint32_t low = p[1];
            if (low < 0xDC00 || low > 0xDFFF)
                throw std::runtime_error("Invalid UTF-16 filename");
            codepoint = 0x10000 + ((codepoint - 0xD800) << 10) + (low - 0xDC00);
            ++p;
        }
        else if (codepoint >= 0xDC00 && codepoint <= 0xDFFF)
            throw std::runtime_error("Invalid UTF-16 filename");

        if (codepoint < 0x80)
            path.push_back(static_cast<char>(codepoint));
        else if (codepoint < 0x800)
        {
            path.push_back(static_cast<char>(0xC0 | (codepoint >> 6)));
            path.push_back(static_cast<char>(0x80 | (codepoint & 0x3F)));
        }
        else if (codepoint < 0x10000)
        {
            path.push_back(static_cast<char>(0xE0 | (codepoint >> 12)));
            path.push_back(static_cast<char>(0x80 | ((codepoint >> 6) & 0x3F)));
            path.push_back(static_cast<char>(0x80 | (codepoint & 0x3F)));
        }
        else
        {
            path.push_back(static_cast<char>(0xF0 | (codepoint >> 18)));
            path.push_back(static_cast<char>(0x80 | ((codepoint >> 12) & 0x3F)));
            path.push_back(static_cast<char>(0x80 | ((codepoint >> 6) & 0x3F)));
            path.push_back(static_cast<char>(0x80 | (codepoint & 0x3F)));
        }
    }
    file = fopen(path.c_str(), "rb");
#endif
    return file;
}

// Keep the layout of FuseOpen.Native.Images.ImageInfo.
struct uImageInfo
{
    int Width;
    int Height;
    int PixelFormat;
};

static int pixel_format(int components)
{
    // FuseOpen.Native.Images.PixelFormat uses the component count for 8-bit pixels.
    return components >= 1 && components <= 4 ? components : 0;
}

static void fill_info(const uImageObject* obj, uImageInfo* result)
{
    result->Width = obj->Width;
    result->Height = obj->Height;
    result->PixelFormat = pixel_format(obj->Components);
}

static int store_image(uImageObject* obj, unsigned char* decoded, int width, int height,
                       int components, uImageInfo* result)
{
    if (!decoded)
        return fail(obj, stbi_failure_reason() ? stbi_failure_reason() : "Image decoding failed");

    const size_t max = static_cast<size_t>(std::numeric_limits<int>::max());
    if (width <= 0 || height <= 0 || pixel_format(components) == 0 ||
        static_cast<size_t>(width) > max / static_cast<size_t>(height) / static_cast<size_t>(components))
    {
        stbi_image_free(decoded);
        return fail(obj, "Invalid or oversized image");
    }

    const size_t count = static_cast<size_t>(width) * height * components;
    try
    {
        std::vector<unsigned char> pixels(decoded, decoded + count);
        stbi_image_free(decoded);
        obj->Pixels.swap(pixels);
        obj->Width = width;
        obj->Height = height;
        obj->Components = components;
        fill_info(obj, result);
        return 0;
    }
    catch (const std::exception& e)
    {
        stbi_image_free(decoded);
        return fail(obj, e.what());
    }
}

EXPORT int STDCALL uLoadImageFromMemory(uImageObject* obj, const char16_t* filename,
                                          const void* data, int size, uImageInfo* result)
{
    (void)filename; // stb_image detects the format from the bytes.
    if (!obj || !result)
        return -1;
    if (!data || size <= 0)
        return fail(obj, "Image data is empty");

    int width = 0, height = 0, components = 0;
    unsigned char* decoded = stbi_load_from_memory(
        static_cast<const stbi_uc*>(data), size, &width, &height, &components, 0);
    return store_image(obj, decoded, width, height, components, result);
}

EXPORT int STDCALL uLoadImage(uImageObject* obj, const char16_t* filename,
                                uImageInfo* result)
{
    if (!obj || !result)
        return -1;
    if (!filename)
        return fail(obj, "Image filename is null");

    try
    {
        std::unique_ptr<FILE, decltype(&fclose)> file(open_utf16_file(filename), &fclose);
        if (!file)
            return fail(obj, "Unable to open image file");

        int width = 0, height = 0, components = 0;
        unsigned char* decoded = stbi_load_from_file(file.get(), &width, &height, &components, 0);
        return store_image(obj, decoded, width, height, components, result);
    }
    catch (const std::exception& e)
    {
        return fail(obj, e.what());
    }
}

static int check_image(uImageObject* obj)
{
    if (obj->Pixels.empty())
        return fail(obj, "No image is loaded");
    return 0;
}

EXPORT int STDCALL uImage_GetDataSize(uImageObject* obj, int* result)
{
    if (!obj || !result)
        return -1;
    if (check_image(obj))
        return -1;
    *result = static_cast<int>(obj->Pixels.size());
    return 0;
}

EXPORT int STDCALL uImage_ReadData(uImageObject* obj, void* result, int byte_count)
{
    if (!obj)
        return -1;
    if (check_image(obj))
        return -1;
    if (!result || byte_count < 0 || static_cast<size_t>(byte_count) != obj->Pixels.size())
        return fail(obj, "Invalid pixel buffer size");
    memcpy(result, obj->Pixels.data(), obj->Pixels.size());
    return 0;
}

