using System;
using System.Collections.Generic;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

/// <summary>
/// Holds one controller instance's transient state and evaluates one ordered transition per step.
/// </summary>
public sealed class SpriteAnimatorPlayback2D
{
    private readonly SpriteAnimatorController2D m_controller;
    private readonly Dictionary<Guid, bool> m_parameters = new();
    private readonly Dictionary<Guid, float> m_floats = new();
    private SpriteAnimatorTransition2D m_transition;
    private double m_transitionElapsed;
    private double m_destinationElapsed;
    private double m_elapsed;

    public SpriteAnimatorPlayback2D(SpriteAnimatorController2D controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        m_controller = controller;
        foreach (SpriteAnimatorParameter2D parameter in controller.parameters)
        {
            if (parameter.id == Guid.Empty)
            {
                continue;
            }
            if (parameter.isFloat)
            {
                m_floats.TryAdd(parameter.id, float.IsFinite(parameter.defaultFloat) ? parameter.defaultFloat : 0f);
            }
            else
            {
                m_parameters.TryAdd(parameter.id, parameter.defaultValue);
            }
        }
        this.state = controller.TryGetState(controller.defaultState, out _) ? controller.defaultState : Guid.Empty;
    }

    public Guid state { get; private set; }

    public SpriteAnimatorPlaybackStatus2D status
        => new(
            state,
            m_elapsed,
            m_transition.to,
            m_transition.id,
            m_transition.to == Guid.Empty ? 0f : (float)(m_transitionElapsed / m_transition.durationSeconds)
        );

    public bool SetBool(
        Guid parameter,
        bool value
    ) {
        if (!m_parameters.ContainsKey(parameter))
        {
            return false;
        }
        m_parameters[parameter] = value;
        return true;
    }

    public bool SetFloat(
        Guid parameter,
        float value
    ) {
        if (!float.IsFinite(value) || !m_floats.ContainsKey(parameter))
        {
            return false;
        }
        m_floats[parameter] = value;
        return true;
    }

    public bool TrySample(out SpriteAsset? sprite)
    {
        bool useDestination = m_transition.to != Guid.Empty && m_transitionElapsed >= m_transition.durationSeconds * 0.5d;
        if (m_controller.TryGetState(useDestination ? m_transition.to : state, out SpriteAnimatorState2D current))
        {
            double elapsed = useDestination ? m_destinationElapsed : m_elapsed;
            Motion motion = ResolveMotion(current);
            if (motion.clip is { } embedded)
            {
                double clipTime = Math.Min(double.MaxValue, elapsed * (embedded.duration / motion.duration));
                sprite = embedded.Sample(clipTime);
                return true;
            }
            if (current.motionID == Guid.Empty && current.motion is { isMissing: false } clip)
            {
                sprite = clip.Sample(elapsed);
                return true;
            }
        }
        sprite = null;
        return false;
    }

    public void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }
        if (!m_controller.TryGetState(state, out SpriteAnimatorState2D current))
        {
            return;
        }

        m_elapsed = AdvanceMotion(m_elapsed, seconds, current.speed);
        if (m_transition.to != Guid.Empty && m_controller.TryGetState(m_transition.to, out SpriteAnimatorState2D destination))
        {
            m_transitionElapsed += seconds;
            m_destinationElapsed = AdvanceMotion(m_destinationElapsed, seconds, destination.speed);
            if (m_transitionElapsed >= m_transition.durationSeconds)
            {
                state = destination.id;
                m_elapsed = m_destinationElapsed;
                m_transition = default;
            }
            return;
        }
        m_transition = default;
        foreach (SpriteAnimatorTransition2D transition in m_controller.transitions)
        {
            if ((transition.from != Guid.Empty && transition.from != state)
                || transition.to == state
                || !m_controller.TryGetState(transition.to, out _)
                || !ExitReached(transition, current)
                || !ConditionsMet(transition.conditions)
            ) {
                continue;
            }
            if (float.IsFinite(transition.durationSeconds) && transition.durationSeconds > 0)
            {
                m_transition = transition;
                m_transitionElapsed = 0d;
                m_destinationElapsed = 0d;
            }
            else
            {
                state = transition.to;
                m_elapsed = 0d;
            }
            return;
        }
    }

    private bool ExitReached(
        SpriteAnimatorTransition2D transition,
        SpriteAnimatorState2D current
    ) {
        if (!transition.hasExitTime)
        {
            return true;
        }
        double duration = ResolveMotion(current).duration;
        if (current.motionID == Guid.Empty && current.motion is { isMissing: false } clip)
        {
            duration = clip.duration;
        }
        return duration > 0d && float.IsFinite(transition.exitTime)
               && m_elapsed >= duration * Math.Max(0f, transition.exitTime);
    }

    private Motion ResolveMotion(SpriteAnimatorState2D current)
    {
        if (m_controller.TryGetClip(current.motionID, out SpriteAnimationClip2D? clip) && clip is not null)
        {
            return new Motion(clip, clip.duration);
        }
        SpriteBlendTree2D? tree = m_controller.FindBlendTree(current.motionID);
        if (tree is null || !m_floats.TryGetValue(tree.parameterID, out float value))
        {
            return default;
        }

        SpriteAnimationClip2D? lower = null;
        SpriteAnimationClip2D? upper = null;
        float low = float.NegativeInfinity;
        float high = float.PositiveInfinity;
        foreach (SpriteBlendChild2D child in tree.children)
        {
            if (!float.IsFinite(child.threshold) || !m_controller.TryGetClip(child.clipID, out clip) || clip is null)
            {
                continue;
            }
            if (child.threshold <= value && child.threshold > low)
            {
                lower = clip;
                low = child.threshold;
            }
            if (child.threshold >= value && child.threshold < high)
            {
                upper = clip;
                high = child.threshold;
            }
        }
        if (lower is null || upper is null || low == high)
        {
            clip = lower ?? upper;
            return new Motion(clip, clip?.duration ?? 0d);
        }

        // Sprite keys are discrete. Blend the cycle length and sample the dominant clip at that phase.
        double weight = ((double)value - low) / ((double)high - low);
        double duration = lower.duration + (upper.duration - lower.duration) * weight;
        return new Motion(weight <= 0.5d ? lower : upper, duration);
    }

    private bool ConditionsMet(SpriteAnimatorCondition2D[]? conditions)
    {
        if (conditions is not null)
        {
            foreach (SpriteAnimatorCondition2D condition in conditions)
            {
                if (!m_parameters.TryGetValue(condition.parameter, out bool value) || value != condition.value)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static double AdvanceMotion(
        double elapsed,
        double seconds,
        float speed
    ) {
        double rate = float.IsFinite(speed) ? Math.Max(0f, speed) : 0f;
        return Math.Min(double.MaxValue, elapsed + seconds * rate);
    }

    private readonly record struct Motion(
        SpriteAnimationClip2D? clip,
        double duration
    );
}

/// <summary>
/// Reports the current state, playback time, and active transition for previews and diagnostics.
/// </summary>
/// <param name="state">
/// The active source state.
/// </param>
/// <param name="stateSeconds">
/// Playback time in the source state after its speed is applied.
/// </param>
/// <param name="destinationState">
/// The destination of the active transition, or an empty ID between transitions.
/// </param>
/// <param name="transition">
/// The active transition ID, or an empty ID between transitions.
/// </param>
/// <param name="transitionProgress">
/// Normalized elapsed time of the current transition.
/// </param>
public readonly record struct SpriteAnimatorPlaybackStatus2D(
    Guid state,
    double stateSeconds,
    Guid destinationState,
    Guid transition,
    float transitionProgress
);
