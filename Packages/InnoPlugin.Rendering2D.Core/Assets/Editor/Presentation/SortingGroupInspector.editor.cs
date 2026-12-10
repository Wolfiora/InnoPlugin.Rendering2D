using System;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Scene;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Uses the project layer names to edit the selected sorting group.
/// </summary>
[EditorInspector(typeof(SortingGroup2D))]
public sealed class SortingGroupInspector : EditorInspector
{
    private readonly SceneQueries m_scenes;

    /// <summary>
    /// Creates the Inspector using live scene property snapshots.
    /// </summary>
    public SortingGroupInspector(SceneQueries scenes)
    {
        m_scenes = scenes;
    }

    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        const string property = nameof(SortingGroup2D.sortingLayer);
        if (target.reference is { } reference
            && m_scenes.GetProperties(reference).FirstOrDefault(item => item.inspection.name == property)
               is { json: { } json } snapshot
        ) {
            var setting = Settings.Get<SortingLayerSettings>(SortingLayerSettings.id);
            Choice[] choices = setting.layers.Select(layer => new Choice(layer.id, layer.name)).ToArray();
            Guid selected = JsonSerializer.Deserialize<Guid>(json);
            content.AddView<Control>(submit =>
            {
                var picker = new ComboBox
                {
                    ItemsSource = choices,
                    SelectedItem = choices.FirstOrDefault(choice => choice.id == selected),
                    PlaceholderText = "Missing layer",
                    IsEnabled = !snapshot.inspection.isReadOnly
                };
                picker.SelectionChanged += (
                    _,
                    _
                ) =>
                {
                    if (picker.SelectedItem is not Choice choice)
                    {
                        return;
                    }
                    submit(() =>
                    {
                        var assignment = new ScenePropertyAssignment
                        {
                            property = property,
                            valueContract = snapshot.contracts[0].contract,
                            json = JsonSerializer.Serialize(choice.id)
                        };
                        _ = context.actions.Execute(context.actions.CreateRequest(SceneActionIDs.SET_PROPERTY, assignment, [reference]));
                    });
                };
                return AvaloniaInspectorControls.CreateRow<Control>("Sorting Layer", picker);
            });
        }
        content.AddPropertyRow(nameof(SortingGroup2D.orderInLayer));
        content.AddPropertyRow(nameof(SortingGroup2D.sortAtRoot));
    }

    private sealed record Choice(
        Guid id,
        string name
    ) {
        public override string ToString() => name;
    }
}
