using System;
using InnoEngine.Reflection;
using InnoEngine.Serialization;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

/// <summary>
/// Stores a named sprite timeline inside an Animation asset.
/// </summary>
[GenerateSerializationConverter]
[StableTypeID("618dc6d3-00a6-4fc1-96d2-c943ad41587c")]
public sealed class SpriteAnimationClip2D : ISerializable
{
    /// <summary>
    /// Gets or sets the stable identity used by states and Blend Trees in the owning Animation.
    /// </summary>
    [SerializableProperty]
    public Guid id { get; set; } = Guid.NewGuid();

    [SerializableProperty]
    public string name { get; set; } = "Clip";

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

    public SpriteAsset? Sample(double seconds) => SpriteClip2D.SampleKeys(seconds, sampleRate, frameCount, loop, keys);

    /// <summary>
    /// Copies this timeline into the shared standalone clip sample shape for timeline tools.
    /// </summary>
    /// <returns>
    /// A detached clip with a separate key array and the same sprite references.
    /// </returns>
    public SpriteClip2D ToPreviewClip()
        => new SpriteClip2D { sampleRate = sampleRate, frameCount = frameCount, loop = loop, keys = [.. keys] };
}
