using System;
using System.Buffers.Binary;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

internal struct Rendering2DFingerprintBuilder
{
    private ulong m_first = 14_695_981_039_346_656_037UL;
    private ulong m_second = 1_099_511_628_211UL;

    public Rendering2DFingerprintBuilder() {}

    internal void Add(bool value) => Add(value ? 1UL : 0UL);

    internal void Add(bool? value)
    {
        Add(value.HasValue);
        if (value.HasValue)
        {
            Add(value.Value);
        }
    }

    internal void Add(int value) => Add(unchecked((ulong)(long)value));

    internal void Add(long value) => Add(unchecked((ulong)value));

    internal void Add(ulong value)
    {
        // Mix whole fields so repeated sprite layouts cannot cancel identical changes at a fixed byte interval.
        unchecked
        {
            m_first = (m_first ^ value) * 1_099_511_628_211UL;
            m_second = RotateLeft(m_second + value, 27) * 0x9E37_79B9_7F4A_7C15UL;
        }
    }

    internal void Add(float value) => Add(BitConverter.SingleToUInt32Bits(value));

    internal void Add(string? value)
    {
        if (value is null)
        {
            Add(-1);
            return;
        }
        Add(value.Length);
        for (int index = 0; index < value.Length; index++)
        {
            Add((int)value[index]);
        }
    }

    internal void Add(Guid value)
    {
        Span<byte> bytes = stackalloc byte[16];
        _ = value.TryWriteBytes(bytes);
        Add(BinaryPrimitives.ReadUInt64LittleEndian(bytes));
        Add(BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]));
    }

    internal void Add(Vector2 value)
    {
        Add(value.x);
        Add(value.y);
    }

    internal void Add(Rect value)
    {
        Add(value.x);
        Add(value.y);
        Add(value.width);
        Add(value.height);
    }

    internal void Add(Color value)
    {
        Add(value.r);
        Add(value.g);
        Add(value.b);
        Add(value.a);
    }

    internal void Add(Color? value)
    {
        Add(value.HasValue);
        if (value.HasValue)
        {
            Add(value.Value);
        }
    }

    internal readonly Rendering2DFrameFingerprint Build() => new(m_first, m_second);

    private static ulong RotateLeft(
        ulong value,
        int offset
    ) => (value << offset) | (value >> (64 - offset));
}
