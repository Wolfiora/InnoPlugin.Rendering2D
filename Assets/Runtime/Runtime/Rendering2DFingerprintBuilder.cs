using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Core;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;
using InnoEngine.Scene;
using InnoEngine.Settings;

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
        for (int index = 0; index < sizeof(ulong); index++)
        {
            Mix((byte)((value >> (index * 8)) & byte.MaxValue));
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
        for (int index = 0; index < bytes.Length; index++)
        {
            Mix(bytes[index]);
        }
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

    private void Mix(byte value)
    {
        m_first = RotateLeft(m_first, 5) ^ value ^ 0x9E37_79B9_7F4A_7C15UL;
        m_second = RotateLeft(m_second, 13)
                   ^ ((ulong)value << 32)
                   ^ 0xC2B2_AE3D_27D4_EB4FUL;
    }

    private static ulong RotateLeft(
        ulong value,
        int offset
    ) => (value << offset) | (value >> (64 - offset));
}
