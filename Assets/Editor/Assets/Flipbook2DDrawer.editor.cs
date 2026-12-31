using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Edits Flipbook2D fields through the active Inspector sample.
/// </summary>
[EditorPropertyDrawer(typeof(ParticleEffect2DAsset), nameof(ParticleEffect2DAsset.flipbookFrames))]
public sealed class Flipbook2DDrawer : EditorPropertyDrawer
{
    private readonly SpriteReference2DDrawer m_sprites = new();

    /// <inheritdoc/>
    public override void Draw(
        InspectorContext ui,
        InspectorProperty property
    ) {
        SpriteReference2D[] frames = property.Get<SpriteReference2D[]>() ?? [];
        if (Flipbook(ui, property.label, ref frames)) property.Set(frames);
    }

    private bool Flipbook(
        InspectorContext ui,
        string label,
        ref SpriteReference2D[] frames
    ) {
        ui.Label($"{label} · {frames.Length}");
        for (int index = 0; index < frames.Length; index++)
        {
            if (m_sprites.Edit(ui, $"Frame {index + 1}", ref frames[index]))
            {
                return true;
            }
            if (index > 0 && ui.Button($"Move frame {index + 1} up"))
            {
                (frames[index - 1], frames[index]) = (frames[index], frames[index - 1]);
                return true;
            }

            if (ui.Button($"Remove frame {index + 1}"))
            {
                frames = [.. frames.Take(index), .. frames.Skip(index + 1)];
                return true;
            }
        }

        if (!ui.Button("Add Flipbook Frame"))
        {
            return false;
        }
        frames = [.. frames, default];
        return true;
    }
}
