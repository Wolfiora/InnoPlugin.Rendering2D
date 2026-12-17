using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

internal sealed class AtlasRaster2D
{
    internal AtlasRaster2D(
        int width,
        int height
    ) : this(width, height, new byte[checked(width * height * 4)]) {}

    internal AtlasRaster2D(
        int width,
        int height,
        byte[] pixels
    ) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length != checked(width * height * 4))
        {
            throw new ArgumentException("RGBA pixel length does not match the raster dimensions.", nameof(pixels));
        }
        this.width = width;
        this.height = height;
        this.pixels = pixels;
    }

    internal int width { get; }
    internal int height { get; }
    internal byte[] pixels { get; }

    internal byte GetAlpha(
        int x,
        int y
    ) => pixels[(y * width + x) * 4 + 3];

    internal void Fill(
        byte red,
        byte green,
        byte blue,
        byte alpha
    ) {
        for (int offset = 0; offset < pixels.Length; offset += 4)
        {
            pixels[offset] = red;
            pixels[offset + 1] = green;
            pixels[offset + 2] = blue;
            pixels[offset + 3] = alpha;
        }
    }

    internal void SetPixel(
        int x,
        int y,
        AtlasRaster2D source,
        int sourceX,
        int sourceY
    ) {
        if ((uint)x >= (uint)width || (uint)y >= (uint)height)
        {
            throw new InvalidDataException("Atlas extrusion exceeded its allocated page bounds.");
        }
        int destinationOffset = (y * width + x) * 4;
        int sourceOffset = (sourceY * source.width + sourceX) * 4;
        source.pixels.AsSpan(sourceOffset, 4).CopyTo(pixels.AsSpan(destinationOffset, 4));
    }
}
