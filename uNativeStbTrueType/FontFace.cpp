#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <exception>
#include <limits>
#include <memory>
#include <stdexcept>
#include <string>
#include <vector>

#define STB_TRUETYPE_IMPLEMENTATION
#include "stb_truetype.h"

#ifdef _WIN32
#define EXPORT extern "C" __declspec(dllexport)
#define STDCALL __stdcall
#else
#define EXPORT extern "C" __attribute__((visibility("default")))
#define STDCALL
#endif

struct uFontObject
{
    std::u16string Error;
    std::vector<unsigned char> FontBytes;
    stbtt_fontinfo Font = {};
    bool FontLoaded = false;
    std::u16string FamilyName;
    std::u16string StyleName;
    std::vector<unsigned char> GlyphPixels;
};

static void set_error(uFontObject* obj, const char* message)
{
    obj->Error.clear();
    for (const unsigned char* p = reinterpret_cast<const unsigned char*>(message); *p; ++p)
        obj->Error.push_back(static_cast<char16_t>(*p));
}

static int fail(uFontObject* obj, const char* message)
{
    set_error(obj, message);
    return -1;
}

EXPORT void STDCALL uInit() {}

EXPORT uFontObject* STDCALL uCreate()
{
    try { return new uFontObject(); }
    catch (...) { return NULL; }
}

EXPORT void STDCALL uRelease(uFontObject* obj)
{
    delete obj;
}

EXPORT const char16_t* STDCALL uGetErrorString(uFontObject* obj)
{
    return obj ? obj->Error.c_str() : u"Invalid font object";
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

struct uFontFaceInfo
{
    const char16_t* FamilyName;
    const char16_t* StyleName;
};

struct uFontLineMetricInfo
{
    float Ascender;
    float Descender;
    float LineHeight;
};

struct uVector2
{
    float X;
    float Y;
};

struct uFontGlyphInfo
{
    uVector2 Advance;
    uVector2 Bearing;
    int BitmapWidth;
    int BitmapHeight;
};

static std::u16string font_name(const stbtt_fontinfo* font, int name_id)
{
    const int ids[][3] = { { 3, 1, 0x409 }, { 3, 10, 0x409 }, { 0, 3, 0 } };
    for (size_t i = 0; i < sizeof(ids) / sizeof(ids[0]); ++i)
    {
        int length = 0;
        const char* bytes = stbtt_GetFontNameString(font, &length,
            ids[i][0], ids[i][1], ids[i][2], name_id);
        if (!bytes || length <= 0 || (length & 1))
            continue;

        std::u16string result;
        for (int j = 0; j < length; j += 2)
            result.push_back(static_cast<char16_t>(
                (static_cast<unsigned char>(bytes[j]) << 8) |
                static_cast<unsigned char>(bytes[j + 1])));
        return result;
    }
    return name_id == 1 ? u"Unknown" : u"Regular";
}

static int load_font(uFontObject* obj, const void* data, int size, uFontFaceInfo* result)
{
    if (!obj || !result)
        return -1;
    if (!data || size < 12)
        return fail(obj, "Font data is empty or too short");

    try
    {
        const unsigned char* input = static_cast<const unsigned char*>(data);
        std::vector<unsigned char> bytes(input, input + size);
        int offset = stbtt_GetFontOffsetForIndex(bytes.data(), 0);
        if (offset < 0 || offset > size - 12)
            return fail(obj, "Unsupported font format");

        stbtt_fontinfo font = {};
        if (!stbtt_InitFont(&font, bytes.data(), offset))
            return fail(obj, "Unable to load font face");

        std::u16string family = font_name(&font, 1);
        std::u16string style = font_name(&font, 2);
        obj->FontBytes.swap(bytes);
        obj->Font = font; // Its pointers now refer into obj->FontBytes.
        obj->FontLoaded = true;
        obj->FamilyName.swap(family);
        obj->StyleName.swap(style);
        obj->GlyphPixels.clear();
        result->FamilyName = obj->FamilyName.c_str();
        result->StyleName = obj->StyleName.c_str();
        return 0;
    }
    catch (const std::exception& e)
    {
        return fail(obj, e.what());
    }
}

EXPORT int STDCALL uLoadFontFaceFromMemory(uFontObject* obj, const void* data,
                                           int size, uFontFaceInfo* result)
{
    return load_font(obj, data, size, result);
}

EXPORT int STDCALL uLoadFontFace(uFontObject* obj, const char16_t* filename,
                                 uFontFaceInfo* result)
{
    if (!obj || !result)
        return -1;
    if (!filename)
        return fail(obj, "Font filename is null");

    try
    {
        std::unique_ptr<FILE, decltype(&fclose)> file(open_utf16_file(filename), &fclose);
        if (!file)
            return fail(obj, "Unable to open font file");
        if (fseek(file.get(), 0, SEEK_END) != 0)
            return fail(obj, "Unable to read font file");
        const long length = ftell(file.get());
        if (length < 12 || length > std::numeric_limits<int>::max() ||
            fseek(file.get(), 0, SEEK_SET) != 0)
            return fail(obj, "Invalid font file size");
        std::vector<unsigned char> bytes(static_cast<size_t>(length));
        const size_t read = fread(bytes.data(), 1, bytes.size(), file.get());
        if (read != bytes.size())
            return fail(obj, "Unable to read font file");
        return load_font(obj, bytes.data(), static_cast<int>(bytes.size()), result);
    }
    catch (const std::exception& e)
    {
        return fail(obj, e.what());
    }
}

static int font_scale(uFontObject* obj, float pixel_size, float* result)
{
    if (!obj->FontLoaded)
        return fail(obj, "No font face is loaded");
    if (!std::isfinite(pixel_size) || pixel_size <= 0)
        return fail(obj, "Invalid font pixel size");
    *result = stbtt_ScaleForMappingEmToPixels(&obj->Font, pixel_size);
    return 0;
}

EXPORT int STDCALL uFontFace_GetLineMetrics(uFontObject* obj, float pixel_size,
                                            uFontLineMetricInfo* result)
{
    if (!obj || !result)
        return -1;
    float scale = 0;
    if (font_scale(obj, pixel_size, &scale))
        return -1;
    int ascender = 0, descender = 0, line_gap = 0;
    stbtt_GetFontVMetrics(&obj->Font, &ascender, &descender, &line_gap);
    result->Ascender = ascender * scale;
    result->Descender = -descender * scale;
    result->LineHeight = (ascender - descender + line_gap) * scale;
    return 0;
}

EXPORT int STDCALL uFontFace_GetKerning(uFontObject* obj, float pixel_size,
                                        unsigned int left, unsigned int right, uVector2* result)
{
    if (!obj || !result)
        return -1;
    float scale = 0;
    if (font_scale(obj, pixel_size, &scale))
        return -1;
    result->X = stbtt_GetCodepointKernAdvance(&obj->Font, static_cast<int>(left),
                                               static_cast<int>(right)) * scale;
    result->Y = 0;
    return 0;
}

EXPORT int STDCALL uFontFace_ContainsGlyph(uFontObject* obj, float pixel_size,
                                           unsigned int codepoint, int* result)
{
    if (!obj || !result)
        return -1;
    float scale = 0;
    if (font_scale(obj, pixel_size, &scale))
        return -1;
    (void)scale;
    *result = codepoint <= 0x10FFFF &&
        stbtt_FindGlyphIndex(&obj->Font, static_cast<int>(codepoint)) != 0;
    return 0;
}

EXPORT int STDCALL uFontFace_RenderGlyph(uFontObject* obj, float pixel_size,
                                         unsigned int codepoint, int mode,
                                         uFontGlyphInfo* result)
{
    if (!obj || !result)
        return -1;
    float scale = 0;
    if (font_scale(obj, pixel_size, &scale))
        return -1;
    if (mode < 0 || mode > 2 || codepoint > 0x10FFFF)
        return fail(obj, "Invalid glyph or render mode");

    int advance = 0, side_bearing = 0;
    stbtt_GetCodepointHMetrics(&obj->Font, static_cast<int>(codepoint),
                                &advance, &side_bearing);
    int x0 = 0, y0 = 0, x1 = 0, y1 = 0;
    stbtt_GetCodepointBitmapBox(&obj->Font, static_cast<int>(codepoint),
                                scale, scale, &x0, &y0, &x1, &y1);
    const int width = mode == 0 ? 0 : x1 - x0;
    const int height = mode == 0 ? 0 : y1 - y0;
    if (width < 0 || height < 0 ||
        (height > 0 && width > std::numeric_limits<int>::max() / height))
        return fail(obj, "Glyph bitmap is too large");

    try
    {
        std::vector<unsigned char> pixels(static_cast<size_t>(width) * height);
        if (!pixels.empty())
        {
            stbtt_MakeCodepointBitmap(&obj->Font, pixels.data(), width, height,
                                     width, scale, scale, static_cast<int>(codepoint));
            if (mode == 2)
                for (size_t i = 0; i < pixels.size(); ++i)
                    pixels[i] = pixels[i] >= 128 ? 255 : 0;
        }
        obj->GlyphPixels.swap(pixels);
        result->Advance = { advance * scale, 0 };
        result->Bearing = { static_cast<float>(x0), static_cast<float>(y0) };
        result->BitmapWidth = width;
        result->BitmapHeight = height;
        return 0;
    }
    catch (const std::exception& e)
    {
        return fail(obj, e.what());
    }
}

EXPORT int STDCALL uFontFace_ReadGlyphBitmap(uFontObject* obj, void* result, int byte_count)
{
    if (!obj)
        return -1;
    if (byte_count < 0 || static_cast<size_t>(byte_count) != obj->GlyphPixels.size() ||
        (byte_count > 0 && !result))
        return fail(obj, "Invalid glyph bitmap buffer size");
    if (byte_count > 0)
        memcpy(result, obj->GlyphPixels.data(), obj->GlyphPixels.size());
    return 0;
}
