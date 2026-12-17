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

internal static class AtlasImageCodec2D
{
    private static readonly byte[] PNG_SIGNATURE = [137, 80, 78, 71, 13, 10, 26, 10];

    internal static AtlasRaster2D Decode(
        ReadOnlySpan<byte> bytes,
        string sourceFormat
    ) => sourceFormat.ToLowerInvariant() switch
    {
        "png" => DecodePng(bytes),
        "tga" => DecodeTga(bytes),
        _ => throw new InvalidDataException(
            $"Atlas composition supports PNG and TGA sources; '{sourceFormat}' remains available as a standalone texture."
        )
    };

    internal static byte[] EncodePng(AtlasRaster2D raster)
    {
        using var output = new MemoryStream();
        output.Write(PNG_SIGNATURE);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, checked((uint)raster.width));
        BinaryPrimitives.WriteUInt32BigEndian(header[4..], checked((uint)raster.height));
        header[8] = 8;
        header[9] = 6;
        WriteChunk(output, "IHDR", header);

        using var filtered = new MemoryStream();
        using (var compressor = new ZLibStream(filtered, CompressionLevel.Optimal, leaveOpen: true))
        {
            int rowBytes = checked(raster.width * 4);
            for (int y = 0; y < raster.height; y++)
            {
                compressor.WriteByte(0);
                compressor.Write(raster.pixels, y * rowBytes, rowBytes);
            }
        }
        WriteChunk(output, "IDAT", filtered.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static AtlasRaster2D DecodePng(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < PNG_SIGNATURE.Length || !bytes[..8].SequenceEqual(PNG_SIGNATURE))
        {
            throw new InvalidDataException("PNG signature is invalid.");
        }
        int width = 0;
        int height = 0;
        byte bitDepth = 0;
        byte colorType = 0;
        byte interlace = 0;
        byte[] palette = [];
        byte[] transparency = [];
        using var compressed = new MemoryStream();
        int offset = 8;
        while (offset < bytes.Length)
        {
            if (offset > bytes.Length - 12)
            {
                throw new InvalidDataException("PNG chunk header is incomplete.");
            }
            int length = checked((int)BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4)));
            offset += 4;
            ReadOnlySpan<byte> type = bytes.Slice(offset, 4);
            offset += 4;
            if (length < 0 || offset > bytes.Length - length - 4)
            {
                throw new InvalidDataException("PNG chunk length is invalid.");
            }
            ReadOnlySpan<byte> data = bytes.Slice(offset, length);
            uint expectedCrc = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset + length, 4));
            if (ComputeCrc(type, data) != expectedCrc)
            {
                throw new InvalidDataException("PNG chunk CRC is invalid.");
            }
            offset += length + 4;
            if (type.SequenceEqual("IHDR"u8))
            {
                if (length != 13)
                {
                    throw new InvalidDataException("PNG IHDR length is invalid.");
                }
                width = checked((int)BinaryPrimitives.ReadUInt32BigEndian(data));
                height = checked((int)BinaryPrimitives.ReadUInt32BigEndian(data[4..]));
                bitDepth = data[8];
                colorType = data[9];
                interlace = data[12];
                if (data[10] != 0 || data[11] != 0)
                {
                    throw new InvalidDataException("PNG compression or filter method is unsupported.");
                }
            }
            else if (type.SequenceEqual("PLTE"u8))
            {
                palette = data.ToArray();
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                transparency = data.ToArray();
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                compressed.Write(data);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                break;
            }
        }
        if (width <= 0 || height <= 0 || bitDepth != 8 || interlace != 0)
        {
            throw new InvalidDataException("Atlas PNG sources require non-interlaced 8-bit pixels.");
        }
        int channels = colorType switch
        {
            0 => 1,
            2 => 3,
            3 => 1,
            4 => 2,
            6 => 4,
            _ => throw new InvalidDataException($"PNG color type {colorType} is unsupported for atlas composition.")
        };
        if (colorType == 3 && (palette.Length == 0 || palette.Length % 3 != 0))
        {
            throw new InvalidDataException("Indexed PNG source has no valid palette.");
        }
        int rowBytes = checked(width * channels);
        int expectedLength = checked((rowBytes + 1) * height);
        var filtered = new byte[expectedLength];
        compressed.Position = 0;
        using (var decompressor = new ZLibStream(compressed, CompressionMode.Decompress, leaveOpen: true))
        {
            int read = 0;
            while (read < filtered.Length)
            {
                int count = decompressor.Read(filtered, read, filtered.Length - read);
                if (count == 0)
                {
                    break;
                }
                read += count;
            }
            if (read != filtered.Length || decompressor.ReadByte() != -1)
            {
                throw new InvalidDataException("PNG decompressed byte length is invalid.");
            }
        }
        byte[] scanlines = Unfilter(filtered, width, height, channels);
        var rgba = new byte[checked(width * height * 4)];
        for (int pixel = 0; pixel < width * height; pixel++)
        {
            int source = pixel * channels;
            int destination = pixel * 4;
            switch (colorType)
            {
                case 0:
                    rgba[destination] = scanlines[source];
                    rgba[destination + 1] = scanlines[source];
                    rgba[destination + 2] = scanlines[source];
                    rgba[destination + 3] = 255;
                    break;
                case 2:
                    rgba[destination] = scanlines[source];
                    rgba[destination + 1] = scanlines[source + 1];
                    rgba[destination + 2] = scanlines[source + 2];
                    rgba[destination + 3] = 255;
                    break;
                case 3:
                    int paletteIndex = scanlines[source];
                    if (paletteIndex * 3 + 2 >= palette.Length)
                    {
                        throw new InvalidDataException("PNG palette index is outside PLTE.");
                    }
                    rgba[destination] = palette[paletteIndex * 3];
                    rgba[destination + 1] = palette[paletteIndex * 3 + 1];
                    rgba[destination + 2] = palette[paletteIndex * 3 + 2];
                    rgba[destination + 3] = paletteIndex < transparency.Length ? transparency[paletteIndex] : (byte)255;
                    break;
                case 4:
                    rgba[destination] = scanlines[source];
                    rgba[destination + 1] = scanlines[source];
                    rgba[destination + 2] = scanlines[source];
                    rgba[destination + 3] = scanlines[source + 1];
                    break;
                case 6:
                    scanlines.AsSpan(source, 4).CopyTo(rgba.AsSpan(destination, 4));
                    break;
            }
        }
        return new AtlasRaster2D(width, height, rgba);
    }

    private static byte[] Unfilter(
        byte[] filtered,
        int width,
        int height,
        int bytesPerPixel
    ) {
        int rowBytes = checked(width * bytesPerPixel);
        var result = new byte[checked(rowBytes * height)];
        int sourceOffset = 0;
        for (int y = 0; y < height; y++)
        {
            byte filter = filtered[sourceOffset++];
            int rowOffset = y * rowBytes;
            int previousOffset = rowOffset - rowBytes;
            for (int x = 0; x < rowBytes; x++)
            {
                byte raw = filtered[sourceOffset++];
                int left = x >= bytesPerPixel ? result[rowOffset + x - bytesPerPixel] : 0;
                int up = y > 0 ? result[previousOffset + x] : 0;
                int upperLeft = y > 0 && x >= bytesPerPixel
                                ? result[previousOffset + x - bytesPerPixel]
                                : 0;
                result[rowOffset + x] = filter switch
                {
                    0 => raw,
                    1 => unchecked((byte)(raw + left)),
                    2 => unchecked((byte)(raw + up)),
                    3 => unchecked((byte)(raw + ((left + up) >> 1))),
                    4 => unchecked((byte)(raw + Paeth(left, up, upperLeft))),
                    _ => throw new InvalidDataException($"PNG filter {filter} is unsupported.")
                };
            }
        }
        return result;
    }

    private static int Paeth(
        int left,
        int up,
        int upperLeft
    ) {
        int estimate = left + up - upperLeft;
        int leftDistance = Math.Abs(estimate - left);
        int upDistance = Math.Abs(estimate - up);
        int diagonalDistance = Math.Abs(estimate - upperLeft);
        return leftDistance <= upDistance && leftDistance <= diagonalDistance
               ? left
               : upDistance <= diagonalDistance ? up : upperLeft;
    }

    private static AtlasRaster2D DecodeTga(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 18)
        {
            throw new InvalidDataException("TGA header is incomplete.");
        }
        int idLength = bytes[0];
        int colorMapType = bytes[1];
        int imageType = bytes[2];
        int width = BinaryPrimitives.ReadUInt16LittleEndian(bytes[12..]);
        int height = BinaryPrimitives.ReadUInt16LittleEndian(bytes[14..]);
        int bitsPerPixel = bytes[16];
        bool grayscale = imageType is 3 or 11;
        bool rle = imageType is 10 or 11;
        if (colorMapType != 0 || imageType is not (2 or 3 or 10 or 11)
            || width <= 0 || height <= 0
            || grayscale && bitsPerPixel != 8
            || !grayscale && bitsPerPixel is not (24 or 32)
        ) {
            throw new InvalidDataException("Atlas TGA sources require unpaletted 8-bit grayscale or 24/32-bit true color pixels.");
        }
        int sourceChannels = bitsPerPixel / 8;
        int offset = checked(18 + idLength);
        var filePixels = new byte[checked(width * height * sourceChannels)];
        int target = 0;
        while (target < filePixels.Length)
        {
            int run = 1;
            bool repeat = false;
            if (rle)
            {
                if (offset >= bytes.Length)
                {
                    throw new InvalidDataException("TGA RLE packet is incomplete.");
                }
                byte header = bytes[offset++];
                repeat = (header & 0x80) != 0;
                run = (header & 0x7F) + 1;
            }
            if (repeat)
            {
                int packetBytes = checked(run * sourceChannels);
                if (offset > bytes.Length - sourceChannels || target > filePixels.Length - packetBytes)
                {
                    throw new InvalidDataException("TGA RLE pixel is incomplete.");
                }
                for (int count = 0; count < run; count++)
                {
                    bytes.Slice(offset, sourceChannels).CopyTo(filePixels.AsSpan(target, sourceChannels));
                    target += sourceChannels;
                }
                offset += sourceChannels;
            }
            else
            {
                int packetBytes = checked(run * sourceChannels);
                if (offset > bytes.Length - packetBytes || target > filePixels.Length - packetBytes)
                {
                    throw new InvalidDataException("TGA pixel packet is incomplete.");
                }
                bytes.Slice(offset, packetBytes).CopyTo(filePixels.AsSpan(target, packetBytes));
                offset += packetBytes;
                target += packetBytes;
            }
        }
        var rgba = new byte[checked(width * height * 4)];
        bool topOrigin = (bytes[17] & 0x20) != 0;
        bool rightOrigin = (bytes[17] & 0x10) != 0;
        for (int fileY = 0; fileY < height; fileY++)
        {
            int y = topOrigin ? fileY : height - 1 - fileY;
            for (int fileX = 0; fileX < width; fileX++)
            {
                int x = rightOrigin ? width - 1 - fileX : fileX;
                int source = (fileY * width + fileX) * sourceChannels;
                int destination = (y * width + x) * 4;
                if (grayscale)
                {
                    rgba[destination] = filePixels[source];
                    rgba[destination + 1] = filePixels[source];
                    rgba[destination + 2] = filePixels[source];
                    rgba[destination + 3] = 255;
                }
                else
                {
                    rgba[destination] = filePixels[source + 2];
                    rgba[destination + 1] = filePixels[source + 1];
                    rgba[destination + 2] = filePixels[source];
                    rgba[destination + 3] = sourceChannels == 4 ? filePixels[source + 3] : (byte)255;
                }
            }
        }
        return new AtlasRaster2D(width, height, rgba);
    }

    private static void WriteChunk(
        Stream output,
        string type,
        ReadOnlySpan<byte> data
    ) {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, checked((uint)data.Length));
        output.Write(length);
        byte[] typeBytes = Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, ComputeCrc(typeBytes, data));
        output.Write(crc);
    }

    private static uint ComputeCrc(
        ReadOnlySpan<byte> type,
        ReadOnlySpan<byte> data
    ) {
        uint crc = uint.MaxValue;
        foreach (byte value in type)
        {
            crc = UpdateCrc(crc, value);
        }
        foreach (byte value in data)
        {
            crc = UpdateCrc(crc, value);
        }
        return ~crc;
    }

    private static uint UpdateCrc(
        uint crc,
        byte value
    ) {
        crc ^= value;
        for (int bit = 0; bit < 8; bit++)
        {
            crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB8_8320u : crc >> 1;
        }
        return crc;
    }
}
