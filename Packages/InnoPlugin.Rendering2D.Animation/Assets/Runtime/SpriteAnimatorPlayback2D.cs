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
    private double m_elapsed;

    public SpriteAnimatorPlayback2D(SpriteAnimatorController2D controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        m_controller = controller;
        foreach (SpriteAnimatorParameter2D parameter in controller.parameters)
        {
            if (parameter.id != Guid.Empty)
            {
                m_parameters.TryAdd(parameter.id, parameter.defaultValue);
            }
        }
        state = controller.TryGetState(controller.defaultState, out _) ? controller.defaultState : Guid.Empty;
    }

    public Guid state { get; private set; }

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

    public bool TrySample(out SpriteAsset? sprite)
    {
        if (m_controller.TryGetState(state, out SpriteAnimatorState2D current)
            && current.motion is { isMissing: false } clip)
        {
            sprite = clip.Sample(m_elapsed);
            return true;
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

        double rate = float.IsFinite(current.speed) ? Math.Max(0f, current.speed) : 0f;
        m_elapsed = Math.Min(double.MaxValue, m_elapsed + seconds * rate);
        foreach (SpriteAnimatorTransition2D transition in m_controller.transitions)
        {
            if ((transition.from != Guid.Empty && transition.from != state)
                || transition.to == state
                || !m_controller.TryGetState(transition.to, out _)
                || !ExitReached(transition, current.motion)
                || !ConditionsMet(transition.conditions))
            {
                continue;
            }
            state = transition.to;
            m_elapsed = 0d;
            return;
        }
    }

    private bool ExitReached(
        SpriteAnimatorTransition2D transition,
        SpriteClip2D? motion
    ) => !transition.hasExitTime
        || (motion is { isMissing: false } clip
            && float.IsFinite(transition.exitTime)
            && m_elapsed >= clip.duration * Math.Max(0f, transition.exitTime));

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
}
