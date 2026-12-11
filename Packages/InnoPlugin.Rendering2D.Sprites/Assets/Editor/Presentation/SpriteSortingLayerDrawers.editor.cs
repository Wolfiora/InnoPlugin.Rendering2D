using System;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using Inno.Plugin.Rendering2D.Core;
using InnoEditor.Interactions;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Sprites;

[EditorPropertyDrawer(typeof(SpriteRenderer2D), nameof(SpriteRenderer2D.sortingLayer))]
internal sealed class SpriteRendererLayerDrawer(EditorContext context) : SpriteSortingLayerDrawer(context);

[EditorPropertyDrawer(typeof(SpriteMask2D), nameof(SpriteMask2D.backLayer))]
internal sealed class SpriteMaskBackLayerDrawer(EditorContext context) : SpriteSortingLayerDrawer(context);

[EditorPropertyDrawer(typeof(SpriteMask2D), nameof(SpriteMask2D.frontLayer))]
internal sealed class SpriteMaskFrontLayerDrawer(EditorContext context) : SpriteSortingLayerDrawer(context);

internal abstract class SpriteSortingLayerDrawer(EditorContext context) : EditorPropertyDrawer
{
    protected override bool BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        string valueJson,
        Action<string> setValue
    ) {
        Guid selected = JsonSerializer.Deserialize<Guid>(valueJson);
        Choice[] choices =
        [
            ..Settings.Get<SortingLayerSettings>(SortingLayerSettings.id).layers.Select(layer => new Choice(layer.id, layer.name)),
            new(null, "Add Sorting Layer...")
        ];
        content.AddView<Control>(submit =>
        {
            var picker = new ComboBox
            {
                ItemsSource = choices,
                SelectedItem = choices.FirstOrDefault(choice => choice.id == selected),
                PlaceholderText = "Missing layer"
            };
            ToolTip.SetTip(picker, "Manage layers in Settings → Project → Rendering → 2D → Sorting Layers.");
            picker.SelectionChanged += (
                _,
                _
            ) =>
            {
                if (picker.SelectedItem is not Choice choice)
                {
                    return;
                }
                if (choice.id is not Guid layer)
                {
                    picker.SelectedItem = choices.FirstOrDefault(item => item.id == selected);
                    submit(() => context.actions.Execute(new EditorActionRequest("editor.settings.open")));
                }
                else if (layer != selected)
                {
                    selected = layer;
                    setValue(JsonSerializer.Serialize(layer));
                }
            };
            return picker;
        });
        return true;
    }

    private sealed record Choice(
        Guid? id,
        string name
    ) {
        public override string ToString() => name;
    }
}
