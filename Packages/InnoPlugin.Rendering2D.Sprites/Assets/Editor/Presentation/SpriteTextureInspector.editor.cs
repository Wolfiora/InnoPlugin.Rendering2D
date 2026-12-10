using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using InnoEditor.Aavalonia;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Adds sprite producer settings alongside the stock texture information.
/// </summary>
[EditorInspector(typeof(TextureAsset))]
public sealed class SpriteTextureInspector : EditorInspector
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        if (target.assetPath is not { } path || !Assets.TryLoad(path, out TextureAsset? texture) || texture is null)
        {
            return;
        }

        if (string.Equals(Path.GetExtension(path.localPath), ".png", StringComparison.OrdinalIgnoreCase))
        {
            AssetImportSettingsSnapshot snapshot = EditorAssets.GetChildSettings(path, SpriteChildContributor.ID);
            if (snapshot.value is SpriteTextureSettings settings)
            {
                content.AddView<Control>(submit =>
                {
                    var mode = new ComboBox
                    {
                        ItemsSource = Enum.GetValues<SpriteImportMode>(),
                        SelectedItem = settings.mode,
                        IsEnabled = !target.isReadOnly
                    };
                    var pixels = new NumericUpDown
                    {
                        Minimum = 0.01m,
                        Maximum = 1_000_000m,
                        Value = (decimal)Math.Clamp(settings.pixelsPerUnit, 0.01f, 1_000_000f),
                        IsEnabled = !target.isReadOnly
                    };
                    var status = new TextBlock();
                    var pivotX = PivotField(settings.pivot.x, target.isReadOnly);
                    var pivotY = PivotField(settings.pivot.y, target.isReadOnly);
                    var regions = new TextBlock { Text = $"{settings.regions.Length} region(s)" };
                    var open = new Button { Content = "Sprite Editor" };
                    var apply = new Button { Content = "Apply", IsEnabled = !target.isReadOnly };
                    var revert = new Button { Content = "Revert", IsEnabled = !target.isReadOnly };
                    string fingerprint = snapshot.fingerprint;
                    open.Click += (
                        _,
                        _
                    ) => submit(() =>
                    {
                        EditorActionRequest request = context.actions.CreateRequest("editor/open-panel", SpriteEditorPanel.ID);
                        _ = context.actions.Execute(request);
                    });
                    apply.Click += (
                        _,
                        _
                    ) => submit(() =>
                    {
                        settings.mode = (SpriteImportMode)(mode.SelectedItem ?? SpriteImportMode.None);
                        settings.pixelsPerUnit = (float)(pixels.Value ?? 100m);
                        settings.pivot = new Vector2((float)(pivotX.Value ?? 0.5m), (float)(pivotY.Value ?? 0.5m));
                        try
                        {
                            bool imported = EditorAssets.SaveChildSettings(path, SpriteChildContributor.ID, settings, fingerprint);
                            fingerprint = EditorAssets.GetChildSettings(path, SpriteChildContributor.ID).fingerprint;
                            status.Text = imported ? "Sprite import settings applied." : "Import failed. The prior sprites remain available.";
                        }
                        catch (InvalidOperationException error)
                        {
                            status.Text = error.Message;
                        }
                    });
                    revert.Click += (
                        _,
                        _
                    ) => submit(() =>
                    {
                        if (EditorAssets.GetChildSettings(path, SpriteChildContributor.ID) is { value: SpriteTextureSettings saved } updated)
                        {
                            settings = saved;
                            fingerprint = updated.fingerprint;
                            mode.SelectedItem = settings.mode;
                            pixels.Value = (decimal)Math.Clamp(settings.pixelsPerUnit, 0.01f, 1_000_000f);
                            pivotX.Value = (decimal)settings.pivot.x;
                            pivotY.Value = (decimal)settings.pivot.y;
                            regions.Text = $"{settings.regions.Length} region(s)";
                            status.Text = string.Empty;
                        }
                    });
                    var layout = new StackPanel
                    {
                        Spacing = 5,
                        Children =
                        {
                            AvaloniaInspectorControls.CreateRow<Control>("Sprite Mode", mode),
                            AvaloniaInspectorControls.CreateRow<Control>("Pixels Per Unit", pixels),
                            AvaloniaInspectorControls.CreateRow<Control>("Pivot", new StackPanel
                            {
                                Orientation = Orientation.Horizontal,
                                Spacing = 4,
                                Children = { pivotX, pivotY }
                            }),
                            regions,
                            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { open, revert, apply } },
                            status
                        }
                    };
                    regions.IsVisible = settings.mode == SpriteImportMode.Multiple;
                    mode.SelectionChanged += (
                        _,
                        _
                    ) => regions.IsVisible = mode.SelectedItem is SpriteImportMode.Multiple;
                    return layout;
                });
            }
        }

        content.AddLabel($"{texture.width} × {texture.height}   •   {texture.colorSpace}   •   {texture.sourceFormat.ToUpperInvariant()}");
        if (texture.sourceFormat == "png")
        {
            content.AddView<Control>(_ =>
            {
                var preview = new Image { Height = 140 };
                preview.AttachedToVisualTree += (
                    _,
                    _
                ) =>
                {
                    try
                    {
                        using ArtifactLease lease = Assets.AcquireArtifact(texture.identity.persistentID, "source");
                        using Stream bytes = lease.OpenRead();
                        preview.Source = new Bitmap(bytes);
                    }
                    catch (IOException)
                    {
                        preview.Source = null;
                    }
                };
                preview.DetachedFromVisualTree += (
                    _,
                    _
                ) =>
                {
                    (preview.Source as IDisposable)?.Dispose();
                    preview.Source = null;
                };
                return preview;
            });
        }
    }

    private static NumericUpDown PivotField(
        float value,
        bool readOnly
    ) => new()
    {
        Minimum = 0,
        Maximum = 1,
        Increment = 0.05m,
        Value = (decimal)value,
        IsEnabled = !readOnly,
        Width = 84
    };
}
