using System;
using InnoEngine.Animation;
using InnoEngine.Core;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Applies a Sprite track driven by an engine Animation state machine.
/// </summary>
[StableTypeID("73354b59-4865-4e21-99c6-cd9d56ed1dbf")]
public sealed class SpriteAnimator2D : GameBehavior, IAnimationControllerPlayer
{
    private readonly SpriteAnimationSampler m_sprites = new();
    private AnimationAsset? m_bound;
    private AnimationControllerPlayback? m_playback;

    /// <summary>
    /// Gets or sets the Animation containing the optional state machine and Sprite tracks.
    /// </summary>
    [SerializableProperty]
    public AnimationAsset? controller { get; set; }

    /// <summary>
    /// Gets or sets the playback rate, where zero pauses progression.
    /// </summary>
    [SerializableProperty]
    public float speed
    {
        get;
        set => field = float.IsFinite(value) ? Math.Max(0f, value) : 0f;
    } = 1f;

    /// <summary>
    /// Gets the current Animation state ID.
    /// </summary>
    public Guid currentState => m_playback?.state ?? Guid.Empty;

    /// <summary>
    /// Gets the active state, target state, and normalized transition progress.
    /// </summary>
    public AnimationControllerStatus playbackStatus => m_playback?.status ?? default;

    bool IAnimationControllerPlayer.TrySampleExtension(
        string bindingID,
        out AnimationExtensionKey? key
    ) {
        if (m_playback is { } playback)
        {
            return playback.TrySampleExtension(bindingID, out key);
        }
        key = null;
        return false;
    }

    /// <summary>
    /// Sets the specified Boolean state machine parameter.
    /// </summary>
    /// <param name="parameter">
    /// The stable parameter ID.
    /// </param>
    /// <param name="value">
    /// The new Boolean value.
    /// </param>
    /// <returns>
    /// True if the controller owns the parameter.
    /// </returns>
    public bool SetBool(
        Guid parameter,
        bool value
    ) => GetPlayback()?.SetBool(parameter, value) == true;

    /// <summary>
    /// Sets the specified Float state machine parameter.
    /// </summary>
    /// <param name="parameter">
    /// The stable parameter ID.
    /// </param>
    /// <param name="value">
    /// The finite parameter value.
    /// </param>
    /// <returns>
    /// True if the controller accepts the value.
    /// </returns>
    public bool SetFloat(
        Guid parameter,
        float value
    ) => GetPlayback()?.SetFloat(parameter, value) == true;

    /// <inheritdoc/>
    protected override void Start() => Apply(GetPlayback());

    /// <inheritdoc/>
    protected override void Update()
    {
        AnimationControllerPlayback? playback = GetPlayback();
        if (speed > 0f)
        {
            playback?.Advance((double)Math.Max(0f, Time.deltaTime) * speed);
        }
        Apply(playback);
    }

    private void Apply(AnimationControllerPlayback? playback)
    {
        if (playback is not null
            && playback.TrySampleExtension(SpriteAnimationValue.BINDING_ID, out AnimationExtensionKey? key)
            && m_sprites.TryResolve(key, out SpriteAsset? sprite)
            && gameObject.TryGetComponent(out SpriteRenderer2D? renderer) && renderer is not null
        ) {
            renderer.sprite = sprite;
        }
    }

    private AnimationControllerPlayback? GetPlayback()
    {
        AnimationAsset? current = controller is { isMissing: false } asset ? asset : null;
        if (!ReferenceEquals(current, m_bound))
        {
            m_bound = current;
            m_sprites.UseOwner(current);
            m_playback = current is null ? null : new AnimationControllerPlayback(current);
        }
        return m_playback;
    }
}
