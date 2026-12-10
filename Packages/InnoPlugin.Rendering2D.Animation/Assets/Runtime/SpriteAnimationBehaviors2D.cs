using System;
using InnoEngine.Core;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

[StableTypeID("936ed6b3-1094-4a9f-b153-5065c2930528")]
public sealed class SpriteClipPlayer2D : GameBehavior
{
    private double m_elapsed;

    [SerializableProperty]
    public SpriteClip2D? clip { get; set; }

    [SerializableProperty]
    public bool playOnStart { get; set; } = true;

    [SerializableProperty]
    public float speed
    {
        get;
        set => field = float.IsFinite(value) ? Math.Max(0f, value) : 0f;
    } = 1f;

    public bool isPlaying { get; private set; }

    public void Play()
    {
        m_elapsed = 0d;
        isPlaying = true;
        Apply();
    }

    public void Pause() => isPlaying = false;

    public void Resume() => isPlaying = true;

    protected override void Start()
    {
        if (playOnStart)
        {
            Play();
        }
    }

    protected override void Update()
    {
        if (isPlaying)
        {
            m_elapsed += (double)Math.Max(0f, Time.deltaTime) * speed;
            Apply();
            if (clip is { loop: false } current && m_elapsed >= current.duration)
            {
                isPlaying = false;
            }
        }
    }

    private void Apply()
    {
        if (clip is { isMissing: false } current
            && gameObject.TryGetComponent(out SpriteRenderer2D? renderer) && renderer is not null
        ) {
            renderer.sprite = current.Sample(m_elapsed);
        }
    }
}

[StableTypeID("73354b59-4865-4e21-99c6-cd9d56ed1dbf")]
public sealed class SpriteAnimator2D : GameBehavior
{
    private SpriteAnimatorController2D? m_bound;
    private SpriteAnimatorPlayback2D? m_playback;

    [SerializableProperty]
    public SpriteAnimatorController2D? controller { get; set; }

    [SerializableProperty]
    public float speed
    {
        get;
        set => field = float.IsFinite(value) ? Math.Max(0f, value) : 0f;
    } = 1f;

    public Guid currentState => m_playback?.state ?? Guid.Empty;

    /// <summary>
    /// Gets the live playback snapshot, or the default snapshot before playback starts.
    /// </summary>
    public SpriteAnimatorPlaybackStatus2D playbackStatus => m_playback?.status ?? default;

    public bool SetBool(
        Guid parameter,
        bool value
    ) => GetPlayback()?.SetBool(parameter, value) == true;

    public bool SetFloat(
        Guid parameter,
        float value
    ) => GetPlayback()?.SetFloat(parameter, value) == true;

    protected override void Start() => Apply(GetPlayback());

    protected override void Update()
    {
        SpriteAnimatorPlayback2D? playback = GetPlayback();
        if (speed > 0f)
        {
            playback?.Advance((double)Math.Max(0f, Time.deltaTime) * speed);
        }
        Apply(playback);
    }

    private void Apply(SpriteAnimatorPlayback2D? playback)
    {
        if (playback is not null && playback.TrySample(out SpriteAsset? sprite)
            && gameObject.TryGetComponent(out SpriteRenderer2D? renderer) && renderer is not null
        ) {
            renderer.sprite = sprite;
        }
    }

    private SpriteAnimatorPlayback2D? GetPlayback()
    {
        SpriteAnimatorController2D? current = controller;
        if (!ReferenceEquals(current, m_bound))
        {
            m_bound = current;
            m_playback = current is { isMissing: false } ? new SpriteAnimatorPlayback2D(current) : null;
        }
        return m_playback;
    }
}
