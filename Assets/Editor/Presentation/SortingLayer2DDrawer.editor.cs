using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Edits SortingLayer2D fields through the active Inspector sample.
/// </summary>
[EditorPropertyDrawer(typeof(SpriteRenderer2D), nameof(SpriteRenderer2D.sortingLayer))]
[EditorPropertyDrawer(typeof(SortingGroup2D), nameof(SortingGroup2D.sortingLayer))]
[EditorPropertyDrawer(typeof(TilemapRenderer2D), nameof(TilemapRenderer2D.sortingLayer))]
[EditorPropertyDrawer(typeof(SpriteMask2D), nameof(SpriteMask2D.sortingLayer))]
[EditorPropertyDrawer(typeof(ParticleSystem2D), nameof(ParticleSystem2D.sortingLayer))]
public sealed class SortingLayer2DDrawer : EditorPropertyDrawer
{
    /// <inheritdoc/>
    public override void Draw(
        InspectorContext ui,
        InspectorProperty property
    ) {
        string current = property.Get<string>();
        SortingLayer2DDefinition[] layers = ui.frame.GetSetting<Rendering2DProjectSettings>().sortingLayers;
        int index = Array.FindIndex(layers, layer => layer.localId == current);
        if (index < 0)
        {
            ui.Label("Missing layer · " + current);
        }
        if (ui.Choice("Sorting Layer", ref index, layers.Select(layer => layer.name).ToArray()))
        {
            property.Set(layers[index].localId);
        }
        ui.Label("Manage layers in Project Settings → Rendering → 2D.");
    }
}
