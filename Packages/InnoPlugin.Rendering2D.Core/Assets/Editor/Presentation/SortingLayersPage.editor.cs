using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using InnoEditor.Interactions;
using InnoEditor.Settings;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Edits the project's ordered layer list without changing existing layer identities.
/// </summary>
[ProjectSettingPath("Project/Rendering/2D/Sorting Layers")]
public sealed class SortingLayersPage : ProjectSettingEditor<SortingLayerSettings>
{
    /// <inheritdoc/>
    public override string section => "Sorting Layers";

    /// <inheritdoc/>
    public override string description => "Drag to set the back-to-front render order.";

    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        SortingLayerSettings setting
    ) => content.AddView<Control>(submit =>
    {
        var rows = new StackPanel { Spacing = 2 };
        var status = new TextBlock();
        var add = new Button { Content = "+ Add Layer", HorizontalAlignment = HorizontalAlignment.Right };
        add.Click += (
            _,
            _
        ) => submit(() =>
        {
            var layers = new List<SortingLayer>(setting.layers);
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (SortingLayer layer in layers)
            {
                names.Add(layer.name);
            }
            string name = "New Layer";
            for (int suffix = 2; names.Contains(name); suffix++)
            {
                name = $"New Layer {suffix}";
            }
            layers.Add(new SortingLayer { id = Guid.NewGuid(), name = name });
            Apply(layers);
            Refresh();
        });
        Refresh();
        return new StackPanel { Spacing = 6, Children = { rows, add, status } };

        void Refresh()
        {
            rows.Children.Clear();
            foreach (SortingLayer layer in setting.layers)
            {
                bool builtIn = layer.id == Guid.Empty;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("28,*,36") };
                var grip = new Border
                {
                    Child = new TextBlock
                    {
                        Text = "≡",
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                ToolTip.SetTip(grip, "Drag to reorder");
                grip.PointerPressed += (
                    _,
                    args
                ) =>
                {
                    if (args.GetCurrentPoint(grip).Properties.IsLeftButtonPressed)
                    {
                        args.Pointer.Capture(grip);
                        args.Handled = true;
                    }
                };
                grip.PointerReleased += (
                    _,
                    args
                ) =>
                {
                    if (!ReferenceEquals(args.Pointer.Captured, grip))
                    {
                        return;
                    }
                    double position = args.GetPosition(rows).Y;
                    args.Pointer.Capture(null);
                    args.Handled = true;
                    int drop = 0;
                    while (drop < rows.Children.Count - 1 && position >= rows.Children[drop].Bounds.Bottom)
                    {
                        drop++;
                    }
                    submit(() =>
                    {
                        var layers = new List<SortingLayer>(setting.layers);
                        int from = layers.FindIndex(item => item.id == layer.id);
                        if (from >= 0 && from != drop && drop < layers.Count)
                        {
                            SortingLayer item = layers[from];
                            layers.RemoveAt(from);
                            layers.Insert(drop, item);
                            Apply(layers);
                            Refresh();
                        }
                    });
                };
                var name = new TextBox { Text = layer.name, IsReadOnly = builtIn };
                name.LostFocus += (
                    _,
                    _
                ) => submit(() =>
                {
                    var layers = new List<SortingLayer>(setting.layers);
                    int index = layers.FindIndex(item => item.id == layer.id);
                    string candidate = name.Text?.Trim() ?? string.Empty;
                    if (!builtIn && index >= 0 && candidate != layers[index].name)
                    {
                        layers[index] = new SortingLayer { id = layer.id, name = candidate };
                        if (!Apply(layers))
                        {
                            name.Text = setting.layers[index].name;
                        }
                    }
                });
                var remove = new Button { Content = "−", IsEnabled = !builtIn };
                ToolTip.SetTip(remove, "Remove layer");
                remove.Click += (
                    _,
                    _
                ) => submit(() =>
                {
                    var layers = new List<SortingLayer>(setting.layers);
                    if (!builtIn && layers.RemoveAll(item => item.id == layer.id) != 0)
                    {
                        Apply(layers);
                        Refresh();
                    }
                });
                Grid.SetColumn(name, 1);
                Grid.SetColumn(remove, 2);
                row.Children.Add(grip);
                row.Children.Add(name);
                row.Children.Add(remove);
                rows.Children.Add(row);
            }
        }

        bool Apply(List<SortingLayer> layers)
        {
            try
            {
                setting.layers = layers.ToArray();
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
