using System;
using InnoEngine.Animation;
using InnoEngine.Core;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Plays one motion's Sprite track directly.
/// </summary>
[StableTypeID("936ed6b3-1094-4a9f-b153-5065c2930528")]
public sealed class SpriteClipPlayer2D : GameBehavior
{
    private readonly SpriteAnimationSampler m_sprites = new();
    private double m_elapsed;

    /// <summary>
    /// Gets or sets the Animation that owns the motion.
    /// </summary>
    [SerializableProperty]
    public AnimationAsset? animation { get; set; }

    /// <summary>
    /// Gets or sets the motion's stable ID. An empty ID selects the first motion.
    /// </summary>
    [SerializableProperty]
    public Guid motionID { get; set; }

    /// <summary>
    /// Gets or sets whether playback starts when the behavior starts.
    /// </summary>
    [SerializableProperty]
    public bool playOnStart { get; set; } = true;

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
    /// Gets whether playback is active.
    /// </summary>
    public bool isPlaying { get; private set; }

    /// <summary>
    /// Starts the motion from its first frame.
    /// </summary>
    public void Play()
    {
        m_elapsed = 0d;
        isPlaying = true;
        Apply();
    }

    /// <summary>
    /// Pauses the motion at its current frame.
    /// </summary>
    public void Pause() => isPlaying = false;

    /// <summary>
    /// Resumes the motion from its current frame.
    /// </summary>
    public void Resume() => isPlaying = true;

    /// <inheritdoc/>
    protected override void Start()
    {
        if (playOnStart)
        {
            Play();
        }
    }

    /// <inheritdoc/>
    protected override void Update()
    {
        if (!isPlaying)
        {
            return;
        }
        m_elapsed += (double)Math.Max(0f, Time.deltaTime) * speed;
        Apply();
    }

    private void Apply()
    {
        AnimationAsset? owner = animation is { isMissing: false } asset ? asset : null;
        m_sprites.UseOwner(owner);
        if (owner is null || !TryGetMotion(owner, out AnimationMotion? motion) || motion is null)
        {
            return;
        }
        if (motion.TrySampleExtension(SpriteAnimationValue.BINDING_ID, m_elapsed, out AnimationExtensionKey? key)
            && m_sprites.TryResolve(key, out SpriteAsset? sprite)
            && gameObject.TryGetComponent(out SpriteRenderer2D? renderer) && renderer is not null
        ) {
            renderer.sprite = sprite;
        }
        if (!motion.loop && m_elapsed >= motion.duration)
        {
            isPlaying = false;
        }
    }

    private bool TryGetMotion(
        AnimationAsset owner,
        out AnimationMotion? motion
    ) {
        if (motionID != Guid.Empty)
        {
            return owner.TryGetMotion(motionID, out motion);
        }
        motion = owner.motions is [var first, ..] ? first : null;
        return motion is not null;
    }
}
