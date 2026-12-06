#pragma once

#include <windows.h>

#include <cstdint>
#include <vector>

namespace skyggn {

// the most pixels a picture is decoded at. a few bytes can claim any size: with ffmpeg's own
// limit (INT_MAX) a 20 byte .qoi claiming 16384 x 16383 pixels took about 1 GB before any pixel
// was read, and a one-colour 40000 x 40000 png inflates 6 GB in windows' codecs.
// shortcut: 128 megapixels, raise it when real photos or panoramas past that lose their thumbnails.
constexpr int64_t kMaxPixels = int64_t{128} << 20;

struct image {
    int width = 0;
    int height = 0;
    std::vector<uint32_t> pixels;  // premultiplied bgra, top-down rows
    bool transparent = false;  // some pixels are not opaque (transparent pictures, the room around a badge)
};

// turns a picture clockwise by 0, 90, 180 or 270 degrees
image rotate(const image& source, int degrees);

// the factor that fits a picture into a thumbnail of `size`, after rotation; never above 1
double fit_scale(double width, double height, int rotation, UINT size);

}  // namespace skyggn
