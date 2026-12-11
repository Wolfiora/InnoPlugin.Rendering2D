using System;
using System.Collections.Generic;
using InnoEngine.Animation;

namespace Inno.Plugin.Rendering2D.Sprites;

internal sealed class SpriteAnimationSampler
{
    private readonly Dictionary<Guid, (AnimationExtensionValue value, SpriteAsset? sprite)> m_decoded = new();
    private AnimationAsset? m_owner;

    internal void UseOwner(AnimationAsset? owner)
    {
        if (!ReferenceEquals(m_owner, owner))
        {
            m_owner = owner;
            m_decoded.Clear();
        }
    }

    internal bool TryResolve(
        AnimationExtensionKey? key,
        out SpriteAsset? sprite
    ) {
        sprite = null;
        if (m_owner is null || key is not { } sample)
        {
            return false;
        }
        if (sample.value is not { } value)
        {
            return true;
        }
        if (m_decoded.TryGetValue(sample.id, out var cached)
            && ReferenceEquals(cached.value, value)
            && cached.sprite is { isMissing: false }
        ) {
            sprite = cached.sprite;
            return true;
        }
        if (!SpriteAnimationValue.TryResolve(m_owner, value, out sprite))
        {
            return false;
        }
        m_decoded[sample.id] = (value, sprite);
        return true;
    }
}
