using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

internal sealed class Rendering2DDocumentFields<TAsset>(
    Rendering2DDocumentView<TAsset> document,
    Action<Action> submit
) where TAsset : AssetObject
{
    internal StackPanel fields { get; } = new() { Spacing = 6 };

    internal void Section(string title) => fields.Children.Add(new TextBlock
    {
        Text = title,
        FontWeight = Avalonia.Media.FontWeight.SemiBold,
        Margin = new Thickness(0, 8, 0, 0)
    });

    internal void Label(string text) => fields.Children.Add(new TextBlock
    {
        Text = text,
        TextWrapping = Avalonia.Media.TextWrapping.Wrap
    });

    internal void Float(
        string label,
        float value,
        Action<TAsset, float> update,
        decimal minimum = -1000000000m,
        decimal maximum = 1000000000m
    ) => Number(label, (decimal)value, minimum, maximum, 0.05m, next => Edit(label, asset => update(asset, (float)next)));

    internal void Integer(
        string label,
        int value,
        Action<TAsset, int> update,
        int minimum = int.MinValue,
        int maximum = int.MaxValue
    ) => Number(label, value, minimum, maximum, 1, next => Edit(label, asset => update(asset, (int)next)));

    internal void Toggle(
        string label,
        bool value,
        Action<TAsset, bool> update
    ) {
        var control = new CheckBox { IsChecked = value, IsEnabled = !document.isReadOnly };
        control.IsCheckedChanged += (
            _,
            _
        ) => Edit(label, asset => update(asset, control.IsChecked == true));
        Row(label, control);
    }

    internal void Text(
        string label,
        string? value,
        Action<TAsset, string> update
    ) {
        var control = new TextBox { Text = value ?? "", IsReadOnly = document.isReadOnly };
        control.LostFocus += (
            _,
            _
        ) =>
        {
            string next = control.Text ?? "";
            if (next != value)
                Edit(label, asset => update(asset, next));
        };
        Row(label, control);
    }

    internal void Choice<TChoice>(
        string label,
        TChoice value,
        Action<TAsset, TChoice> update
    ) where TChoice : struct, Enum {
        var control = new ComboBox
        {
            ItemsSource = Enum.GetValues<TChoice>(),
            SelectedItem = value,
            IsEnabled = !document.isReadOnly
        };
        control.SelectionChanged += (
            _,
            _
        ) =>
        {
            if (control.SelectedItem is TChoice next)
                Edit(label, asset => update(asset, next));
        };
        Row(label, control);
    }

    internal void Button(
        string label,
        Action activate,
        bool mutates = true
    ) {
        var control = new Button { Content = label, IsEnabled = !mutates || !document.isReadOnly };
        control.Click += (
            _,
            _
        ) => submit(activate);
        fields.Children.Add(control);
    }

    internal void Edit(
        string label,
        Action<TAsset> update
    ) => submit(() => document.Edit("Edit " + label, update, label));

    internal void Row(
        string label,
        Control control
    ) {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,3*"), ColumnSpacing = 8 };
        row.Children.Add(new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });
        Grid.SetColumn(control, 1);
        row.Children.Add(control);
        fields.Children.Add(row);
    }

    private void Number(
        string label,
        decimal value,
        decimal minimum,
        decimal maximum,
        decimal increment,
        Action<decimal> update
    ) {
        var control = new NumericUpDown
        {
            Value = Math.Clamp(value, minimum, maximum),
            Minimum = minimum,
            Maximum = maximum,
            Increment = increment,
            IsReadOnly = document.isReadOnly,
            ShowButtonSpinner = !document.isReadOnly
        };
        control.ValueChanged += (
            _,
            args
        ) =>
        {
            if (args.NewValue is decimal next)
                update(next);
        };
        Row(label, control);
    }
}
