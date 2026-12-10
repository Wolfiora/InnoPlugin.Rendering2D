using System;
using InnoEngine.Assets;
using InnoEngine.Reflection;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Animation;

[StableTypeID("0ad5bcfe-c90b-49a2-912c-9f2bb4c94eab")]
public record struct SpriteAnimatorParameter2D
{
    public SpriteAnimatorParameter2D() {}

    [SerializableProperty]
    public Guid id { get; set; } = Guid.NewGuid();

    [SerializableProperty]
    public string name { get; set; } = "Parameter";

    [SerializableProperty]
    public bool defaultValue { get; set; }

    [SerializableProperty]
    public bool isFloat { get; set; }

    [SerializableProperty]
    public float defaultFloat { get; set; }
}

[StableTypeID("0d3e0899-bba4-4243-b51a-a2305216d4b0")]
public record struct SpriteAnimatorState2D
{
    public SpriteAnimatorState2D() {}

    [SerializableProperty]
    public Guid id { get; set; } = Guid.NewGuid();

    [SerializableProperty]
    public string name { get; set; } = "State";

    [SerializableProperty]
    public SpriteClip2D? motion { get; set; }

    /// <summary>
    /// Gets or sets the embedded clip or Blend Tree ID. An empty ID uses the standalone motion.
    /// </summary>
    [SerializableProperty]
    public Guid motionID { get; set; }

    [SerializableProperty]
    public float x { get; set; }

    [SerializableProperty]
    public float y { get; set; }

    [SerializableProperty]
    public float speed { get; set; } = 1f;
}

[StableTypeID("d2efbcd3-a338-4cb5-b17b-16b9b6d0546d")]
public record struct SpriteAnimatorCondition2D
{
    [SerializableProperty]
    public Guid parameter { get; set; }

    [SerializableProperty]
    public bool value { get; set; }
}

[StableTypeID("177798ed-7316-4902-bd10-d86435e0ccc9")]
public record struct SpriteAnimatorTransition2D
{
    public SpriteAnimatorTransition2D() {}

    [SerializableProperty]
    public Guid id { get; set; } = Guid.NewGuid();

    [SerializableProperty]
    public Guid from { get; set; }

    [SerializableProperty]
    public Guid to { get; set; }

    [SerializableProperty]
    public bool hasExitTime { get; set; }

    [SerializableProperty]
    public float exitTime { get; set; } = 1f;

    /// <summary>
    /// Gets or sets the transition length in seconds. Zero switches states immediately.
    /// </summary>
    [SerializableProperty]
    public float durationSeconds { get; set; }

    [SerializableProperty]
    public SpriteAnimatorCondition2D[] conditions { get; set; } = [];
}

[StableTypeID("c040c42a-6841-43d3-9386-c99278a7ddd7")]
public sealed class SpriteAnimatorController2D : AssetObject
{
    [SerializableProperty]
    public Guid defaultState { get; set; }

    [SerializableProperty]
    public SpriteAnimatorParameter2D[] parameters
    {
        get;
        set => field = value ?? [];
    } = [];

    [SerializableProperty]
    public SpriteAnimatorState2D[] states
    {
        get;
        set => field = value ?? [];
    } = [];

    [SerializableProperty]
    public SpriteAnimatorTransition2D[] transitions
    {
        get;
        set => field = value ?? [];
    } = [];

    /// <summary>
    /// Gets or sets the clips owned by this Animation asset.
    /// </summary>
    [SerializableProperty]
    public SpriteAnimationClip2D[] clips
    {
        get;
        set => field = value ?? [];
    } = [];

    /// <summary>
    /// Gets or sets the Blend Trees owned by this Animation asset.
    /// </summary>
    [SerializableProperty]
    public SpriteBlendTree2D[] blendTrees
    {
        get;
        set => field = value ?? [];
    } = [];

    public bool TryGetClip(
        Guid id,
        out SpriteAnimationClip2D? clip
    ) {
        foreach (SpriteAnimationClip2D candidate in clips)
        {
            if (candidate is not null && id != Guid.Empty && candidate.id == id)
            {
                clip = candidate;
                return true;
            }
        }
        clip = null;
        return false;
    }

    public SpriteBlendTree2D? FindBlendTree(Guid id)
    {
        foreach (SpriteBlendTree2D tree in blendTrees)
        {
            if (tree is not null && id != Guid.Empty && tree.id == id)
            {
                return tree;
            }
        }
        return null;
    }

    public bool TryGetState(
        Guid id,
        out SpriteAnimatorState2D state
    ) {
        foreach (SpriteAnimatorState2D candidate in states)
        {
            if (id != Guid.Empty && candidate.id == id)
            {
                state = candidate;
                return true;
            }
        }
        state = default;
        return false;
    }
}
