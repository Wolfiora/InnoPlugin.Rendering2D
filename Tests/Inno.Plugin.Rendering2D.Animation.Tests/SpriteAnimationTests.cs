using System;
using Xunit;
using Inno.Plugin.Rendering2D.Animation;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Tests;

public sealed class SpriteAnimationTests
{
    [Fact]
    public void SpriteKeysHoldAcrossFramesAndLoopOnTheExactBoundary()
    {
        var first = new SpriteAsset();
        var next = new SpriteAsset();
        var clip = new SpriteClip2D
        {
            sampleRate = 8,
            frameCount = 8,
            keys = [new SpriteKey2D { frame = 3, sprite = next }, new SpriteKey2D { frame = 0, sprite = first }]
        };

        Assert.Same(first, clip.Sample(-1d));
        Assert.Same(first, clip.Sample(0.374d));
        Assert.Same(next, clip.Sample(0.375d));
        Assert.Same(first, clip.Sample(1d));
        clip.loop = false;
        Assert.Same(next, clip.Sample(1d));
        Assert.Same(next, clip.Sample(double.MaxValue));
    }

    [Fact]
    public void OrderedTransitionsWaitForBothExitTimeAndInstanceLocalCondition()
    {
        var clip = new SpriteClip2D { sampleRate = 8, frameCount = 8 };
        var idle = new SpriteAnimatorState2D { name = "Idle", motion = clip };
        var walk = new SpriteAnimatorState2D { name = "Walk", motion = clip };
        var fallback = new SpriteAnimatorState2D { name = "Other", motion = clip };
        var moving = new SpriteAnimatorParameter2D { name = "Moving" };
        var condition = new SpriteAnimatorCondition2D { parameter = moving.id, value = true };
        var controller = new SpriteAnimatorController2D
        {
            defaultState = idle.id,
            states = [idle, walk, fallback],
            parameters = [moving],
            transitions =
            [
                new SpriteAnimatorTransition2D { from = idle.id, to = Guid.NewGuid(), conditions = [condition] },
                new SpriteAnimatorTransition2D { from = idle.id, to = walk.id, hasExitTime = true, conditions = [condition] },
                new SpriteAnimatorTransition2D { from = idle.id, to = fallback.id, hasExitTime = true, conditions = [condition] }
            ]
        };
        var active = new SpriteAnimatorPlayback2D(controller);
        var other = new SpriteAnimatorPlayback2D(controller);

        Assert.True(active.SetBool(moving.id, true));
        Assert.False(active.SetBool(Guid.NewGuid(), true));
        active.Advance(0.75d);
        Assert.Equal(idle.id, active.state);
        active.Advance(0.25d);
        Assert.Equal(walk.id, active.state);
        other.Advance(2d);
        Assert.Equal(idle.id, other.state);
    }

    [Fact]
    public void AnyStateTransitionsDoNotChainDuringOneStep()
    {
        var idle = new SpriteAnimatorState2D();
        var walk = new SpriteAnimatorState2D();
        var run = new SpriteAnimatorState2D();
        var playback = new SpriteAnimatorPlayback2D(new SpriteAnimatorController2D
        {
            defaultState = idle.id,
            states = [idle, walk, run],
            transitions = [new SpriteAnimatorTransition2D { from = walk.id, to = run.id }, new SpriteAnimatorTransition2D { to = walk.id }]
        });

        playback.Advance(0d);
        Assert.Equal(walk.id, playback.state);
        playback.Advance(0d);
        Assert.Equal(run.id, playback.state);
    }

    [Fact]
    public void TimedTransitionReportsLiveProgressAndSamplesTheDestination()
    {
        var first = new SpriteAsset();
        var second = new SpriteAsset();
        var idleClip = new SpriteAnimationClip2D { keys = [new SpriteKey2D { sprite = first }] };
        var runClip = new SpriteAnimationClip2D { keys = [new SpriteKey2D { sprite = second }] };
        var idle = new SpriteAnimatorState2D { motionID = idleClip.id };
        var run = new SpriteAnimatorState2D { motionID = runClip.id };
        var transition = new SpriteAnimatorTransition2D { from = idle.id, to = run.id, durationSeconds = 0.5f };
        var playback = new SpriteAnimatorPlayback2D(new SpriteAnimatorController2D
        {
            clips = [idleClip, runClip],
            defaultState = idle.id,
            states = [idle, run],
            transitions = [transition]
        });

        playback.Advance(0d);
        Assert.Equal(transition.id, playback.status.transition);
        Assert.Equal(run.id, playback.status.destinationState);
        Assert.Equal(0f, playback.status.transitionProgress);
        Assert.True(playback.TrySample(out SpriteAsset? before));
        Assert.Same(first, before);

        playback.Advance(0.25d);
        Assert.Equal(0.5f, playback.status.transitionProgress);
        Assert.True(playback.TrySample(out SpriteAsset? during));
        Assert.Same(second, during);

        playback.Advance(0.25d);
        Assert.Equal(run.id, playback.status.state);
        Assert.Equal(Guid.Empty, playback.status.transition);
        Assert.Equal(0.5d, playback.status.stateSeconds);
    }

    [Fact]
    public void BlendTreeUsesAnInstanceParameterAndNormalizesClipPhase()
    {
        var first = new SpriteAsset();
        var next = new SpriteAsset();
        var last = new SpriteAsset();
        var slow = new SpriteAnimationClip2D
        {
            frameCount = 8,
            sampleRate = 8,
            keys = [new SpriteKey2D { sprite = first }, new SpriteKey2D { frame = 4, sprite = next }]
        };
        var fast = new SpriteAnimationClip2D
        {
            frameCount = 16,
            sampleRate = 8,
            keys = [new SpriteKey2D { sprite = last }]
        };
        var velocity = new SpriteAnimatorParameter2D { name = "Speed", isFloat = true };
        var tree = new SpriteBlendTree2D
        {
            parameterID = velocity.id,
            children = [new SpriteBlendChild2D { clipID = fast.id, threshold = 1f }, new SpriteBlendChild2D { clipID = slow.id }]
        };
        var motion = new SpriteAnimatorState2D { motionID = tree.id };
        var model = new SpriteAnimatorController2D
        {
            clips = [slow, fast],
            blendTrees = [tree],
            parameters = [velocity],
            defaultState = motion.id,
            states = [motion]
        };
        var playback = new SpriteAnimatorPlayback2D(model);
        var other = new SpriteAnimatorPlayback2D(model);

        Assert.False(playback.SetBool(velocity.id, true));
        Assert.False(playback.SetFloat(velocity.id, float.NaN));
        Assert.True(playback.SetFloat(velocity.id, 0.25f));
        playback.Advance(0.6d);
        other.Advance(0.6d);
        Assert.True(playback.TrySample(out SpriteAsset? blended));
        Assert.Same(first, blended);
        Assert.True(other.TrySample(out SpriteAsset? unblended));
        Assert.Same(next, unblended);
        Assert.True(playback.SetFloat(velocity.id, 2f));
        Assert.True(playback.TrySample(out SpriteAsset? clamped));
        Assert.Same(last, clamped);
    }
}
