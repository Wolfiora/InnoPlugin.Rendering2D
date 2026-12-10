using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Layout;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Settings;
using InnoEngine.Assets;
using InnoEngine.Rendering;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Provides pipeline and batching controls for the staged 2D project settings.
/// </summary>
[ProjectSettingPath("Project/Rendering/2D/Renderer")]
public sealed class Rendering2DProjectSettingsEditor : ProjectSettingEditor<Rendering2DProjectSettings>
{
    /// <inheritdoc/>
    public override string section => "Renderer";

    /// <inheritdoc/>
    public override string description => "Configure project-wide 2D rendering pipeline and batching limits.";

    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        Rendering2DProjectSettings setting
    ) => content.AddView<Control>(submit =>
    {
        var path = new TextBox { Text = setting.pipeline?.assetPath.ToString(), PlaceholderText = "2D pipeline source path" };
        var status = new TextBlock { Text = setting.pipeline?.name ?? "No pipeline configured" };
        var fields = new StackPanel { Spacing = 8, Children = { status, AvaloniaInspectorControls.CreateRow<Control>("Pipeline", path) } };
        var buttons = new StackPanel { Spacing = 6, Orientation = Orientation.Horizontal };
        var assign = new Button { Content = "Assign Pipeline" };
        var useDefault = new Button { Content = "Use Plugin Default Pipeline" };
        assign.Click += (
            _,
            _
        ) => submit(() => Assign(() => AssetPath.Parse(path.Text ?? string.Empty)));
        useDefault.Click += (
            _,
            _
        ) => submit(() => Assign(() => Assets.LocalPath("Pipelines/Default2D.irenderpipeline")));
        buttons.Children.Add(assign);
        buttons.Children.Add(useDefault);
        fields.Children.Add(buttons);
        Rendering2DSettingsControls.AddNumber(
            fields, "Default Pixels Per Unit", (decimal)setting.defaultPixelsPerUnit, 0.001m, 0.1m,
            value => submit(() => setting.defaultPixelsPerUnit = (float)value)
        );
        Rendering2DSettingsControls.AddNumber(
            fields, "Maximum Quads Per Frame", setting.maximumQuadsPerFrame, 1, 1,
            value => submit(() => setting.maximumQuadsPerFrame = (int)value)
        );
        Rendering2DSettingsControls.AddNumber(
            fields, "Maximum Quads Per Batch", setting.maximumQuadsPerBatch, 1, 1,
            value => submit(() => setting.maximumQuadsPerBatch = (int)value)
        );
        Rendering2DSettingsControls.AddNumber(
            fields, "Maximum Tiled Sprite Quads", setting.maximumTiledSpriteQuads, 1, 1,
            value => submit(() => setting.maximumTiledSpriteQuads = (int)value)
        );
        return fields;

        void Assign(Func<AssetPath> resolve)
        {
            try
            {
                RenderPipelineAsset candidate = Assets.Load<RenderPipelineAsset>(resolve());
                if (candidate.pipelineTypeId != Rendering2DIds.pipeline)
                {
                    status.Text = "Choose a 2D Pipeline.";
                    return;
                }
                setting.pipeline = candidate;
                path.Text = candidate.assetPath.ToString();
                status.Text = candidate.name;
            }
            catch (Exception failure) when (failure is ArgumentException or InvalidOperationException or System.IO.IOException)
            {
                status.Text = failure.Message;
            }
        }
    });
}

/// <summary>
/// Provides the sorting-layer section of the unified 2D Project Settings page.
/// </summary>
[ProjectSettingPath("Project/Rendering/2D/Sorting Layers", order: 100)]
public sealed class Rendering2DSortingLayersProjectSettingsEditor : ProjectSettingEditor<Rendering2DProjectSettings>
{
    /// <inheritdoc/>
    public override string section => "Sorting Layers";

    /// <inheritdoc/>
    public override string description => "Configure sorting-layer names and order. IDs are generated automatically as projectId.name.";

    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        Rendering2DProjectSettings setting
    ) => content.AddView<Control>(submit =>
    {
        var rows = new StackPanel { Spacing = 8 };
        var status = new TextBlock();
        var newName = new TextBox { Text = "Layer", PlaceholderText = "New layer name" };
        var create = new Button { Content = "Add Sorting Layer" };
        var fields = new StackPanel { Spacing = 8, Children = { rows, status, AvaloniaInspectorControls.CreateRow<Control>("Name", newName) } };
        int newOrder = 0;
        Rendering2DSettingsControls.AddNumber(fields, "New Order", 0, int.MinValue, 1, value => newOrder = (int)value);
        fields.Children.Add(create);
        create.Click += (
            _,
            _
        ) => submit(() =>
        {
            if (!string.IsNullOrWhiteSpace(newName.Text))
            {
                var layers = new List<SortingLayer2DDefinition>(setting.sortingLayers)
                {
                    new SortingLayer2DDefinition(newName.Text!, newOrder)
                };
                if (Apply(layers))
                {
                    RefreshRows();
                }
            }
        });
        RefreshRows();
        return fields;

        void RefreshRows()
        {
            rows.Children.Clear();
            for (int index = 0; index < setting.sortingLayers.Length; index++)
            {
                int layerIndex = index;
                SortingLayer2DDefinition layer = setting.sortingLayers[index];
                var row = new StackPanel { Spacing = 6 };
                var name = new TextBox { Text = layer.name, PlaceholderText = "Layer name" };
                name.LostFocus += (
                    _,
                    _
                ) => submit(() =>
                {
                    var layers = new List<SortingLayer2DDefinition>(setting.sortingLayers);
                    SortingLayer2DDefinition current = layers[layerIndex];
                    layers[layerIndex] = current.With(name.Text ?? string.Empty, current.order);
                    _ = Apply(layers);
                });
                row.Children.Add(AvaloniaInspectorControls.CreateRow<Control>("Name", name));
                Rendering2DSettingsControls.AddNumber(row, "Order", layer.order, int.MinValue, 1, value => submit(() =>
                {
                    var layers = new List<SortingLayer2DDefinition>(setting.sortingLayers);
                    SortingLayer2DDefinition current = layers[layerIndex];
                    layers[layerIndex] = current.With(current.name, (int)value);
                    _ = Apply(layers);
                }));
                if (index > 0)
                {
                    var remove = new Button { Content = "Remove" };
                    remove.Click += (
                        _,
                        _
                    ) => submit(() =>
                    {
                        var layers = new List<SortingLayer2DDefinition>(setting.sortingLayers);
                        layers.RemoveAt(layerIndex);
                        if (Apply(layers))
                        {
                            RefreshRows();
                        }
                    });
                    row.Children.Add(remove);
                }
                rows.Children.Add(row);
            }
        }

        bool Apply(IEnumerable<SortingLayer2DDefinition> layers)
        {
            try
            {
                setting.SetSortingLayers(layers);
                status.Text = string.Empty;
                return true;
            }
            catch (ArgumentException failure)
            {
                status.Text = failure.Message;
                return false;
            }
        }
    });
}

internal static class Rendering2DSettingsControls
{
    internal static void AddNumber(
        StackPanel fields,
        string label,
        decimal value,
        decimal minimum,
        decimal increment,
        Action<decimal> changed
    ) {
        var input = new NumericUpDown
        {
            Value = value,
            Minimum = minimum,
            Maximum = int.MaxValue,
            Increment = increment
        };
        input.ValueChanged += (
            _,
            args
        ) =>
        {
            if (args.NewValue is decimal edited)
            {
                changed(edited);
            }
        };
        fields.Children.Add(AvaloniaInspectorControls.CreateRow<Control>(label, input));
    }
}
