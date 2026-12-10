using System;
using InnoEngine.Assets;
using InnoEngine.Reflection;
using InnoEngine.Serialization;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

[StableTypeID("d2c02b93-124b-42ec-a50b-7ba344fc8145")]
public record struct SpriteKey2D
{
    public SpriteKey2D() {}

    [SerializableProperty]
    public Guid id { get; set; } = Guid.NewGuid();

    [SerializableProperty]
    public int frame { get; set; }

    [SerializableProperty]
    public SpriteAsset? sprite { get; set; }
}

[StableTypeID("922fe474-556d-44e4-9265-d66971c091ec")]
public sealed class SpriteClip2D : AssetObject
{
    [SerializableProperty]
    public int sampleRate
    {
        get;
        set => field = Math.Clamp(value, 1, 240);
    } = 12;

    [SerializableProperty]
    public int frameCount
    {
        get;
        set => field = Math.Max(1, value);
    } = 1;

    [SerializableProperty]
    public bool loop { get; set; } = true;

    [SerializableProperty]
    public SpriteKey2D[] keys
    {
        get;
        set => field = value ?? [];
    } = [];

    public double duration => (double)frameCount / sampleRate;

    public SpriteAsset? Sample(double seconds) => SampleKeys(seconds, sampleRate, frameCount, loop, keys);

    internal static SpriteAsset? SampleKeys(
        double seconds,
        int sampleRate,
        int frameCount,
        bool loop,
        SpriteKey2D[] keys
    ) {
        if (!double.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        double time = Math.Max(0d, seconds);
        double duration = (double)frameCount / sampleRate;
        double position = loop ? time % duration : Math.Min(time, duration);
        int frame = Math.Clamp((int)Math.Floor(position * sampleRate), 0, frameCount - 1);
        int last = -1;
        SpriteAsset? sprite = null;
        foreach (SpriteKey2D key in keys)
        {
            if (key.frame >= 0 && key.frame <= frame && key.frame >= last)
            {
                last = key.frame;
                sprite = key.sprite;
            }
        }
        return sprite;
    }
}
