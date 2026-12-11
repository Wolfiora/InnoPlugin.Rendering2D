using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using InnoEditor.Aavalonia;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Edits Atlas packing inputs and previews the imported pages.
/// </summary>
[EditorInspector(typeof(SpriteAtlasAsset))]
public sealed class SpriteAtlasInspector : EditorInspector
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        if (target.assetPath is not { } path || !Assets.TryLoad(path, out SpriteAtlasAsset? atlas) || atlas is null)
        {
            return;
        }

        var draft = new SpriteAtlasAsset
        {
            master = atlas.master,
            objects = atlas.objects.ToArray(),
            includeInBuild = atlas.includeInBuild,
            scale = atlas.scale,
            pageSize = atlas.pageSize,
            padding = atlas.padding
        };
        SpriteAsset? pending = null;
        if (!target.isReadOnly)
        {
            content.AddAssetReference<SpriteAtlasAsset>(
                "Master Atlas",
                Token(draft.master),
                token => draft.master = Resolve<SpriteAtlasAsset>(token),
                path
            );
            content.AddAssetReference<SpriteAsset>(
                "Object for Packing",
                null,
                token => pending = Resolve<SpriteAsset>(token),
                path
            );
        }

        content.AddView<Control>(submit =>
        {
            var layout = new StackPanel { Spacing = 6 };
            var included = new CheckBox { IsChecked = draft.includeInBuild, IsEnabled = !target.isReadOnly };
            var scale = Field((decimal)draft.scale, 0.01m, 1m, 0.05m);
            var size = Field(draft.pageSize, 32, 4096, 32);
            var padding = Field(draft.padding, 0, 32, 1);
            var objects = new ListBox { MaxHeight = 140 };
            var pages = new ComboBox();
            var regions = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            var image = new Image { Height = 180 };
            var status = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            layout.Children.Add(AvaloniaInspectorControls.CreateRow<Control>("Include in Build", included));
            layout.Children.Add(AvaloniaInspectorControls.CreateRow<Control>("Variant Scale", scale));
            layout.Children.Add(AvaloniaInspectorControls.CreateRow<Control>("Max Page Size", size));
            layout.Children.Add(AvaloniaInspectorControls.CreateRow<Control>("Padding", padding));
            layout.Children.Add(new TextBlock { Text = "Objects for Packing" });
            layout.Children.Add(objects);
            if (!target.isReadOnly)
            {
                var add = new Button { Content = "Add Selected Sprite" };
                var remove = new Button { Content = "Remove" };
                var pack = new Button { Content = "Pack Preview" };
                var buttons = new StackPanel { Spacing = 6, Orientation = Avalonia.Layout.Orientation.Horizontal };
                buttons.Children.Add(add);
                buttons.Children.Add(remove);
                buttons.Children.Add(pack);
                layout.Children.Add(buttons);
                add.Click += (_, _) =>
                {
                    if (pending is { } sprite
                        && !draft.objects.Any(item => item.identity.persistentID == sprite.identity.persistentID))
                    {
                        draft.objects = [.. draft.objects, sprite];
                        RefreshObjects();
                    }
                };
                remove.Click += (_, _) =>
                {
                    int selected = objects.SelectedIndex;
                    draft.objects = draft.objects.Where((_, index) => index != selected).ToArray();
                    RefreshObjects();
                };
                pack.Click += (_, _) => submit(() =>
                {
                    if (draft.master?.identity.persistentID == atlas.identity.persistentID || draft.master?.master is not null)
                    {
                        status.Text = "A variant must reference a different master atlas.";
                        return;
                    }
                    draft.includeInBuild = included.IsChecked == true;
                    draft.scale = (float)(scale.Value ?? 0.5m);
                    draft.pageSize = (int)(size.Value ?? 1024m);
                    draft.padding = (int)(padding.Value ?? 2m);
                    try
                    {
                        if (!EditorAssets.Save(path, draft) || !Assets.TryLoad(path, out SpriteAtlasAsset? loaded) || loaded is null)
                        {
                            status.Text = "Packing failed. The previous pages remain available.";
                            return;
                        }
                        atlas = loaded;
                        RefreshPages();
                        status.Text = $"{atlas.placements.Length} region(s) on {atlas.pages.Length} page(s).";
                    }
                    catch (Exception error) when (error is IOException or InvalidOperationException)
                    {
                        status.Text = error.Message;
                    }
                });
            }
            layout.Children.Add(pages);
            layout.Children.Add(image);
            layout.Children.Add(regions);
            layout.Children.Add(status);
            pages.SelectionChanged += (_, _) => submit(RefreshImage);
            layout.AttachedToVisualTree += (_, _) => submit(RefreshImage);
            layout.DetachedFromVisualTree += (_, _) => ClearImage();
            RefreshObjects();
            RefreshPages();
            return layout;

            NumericUpDown Field(decimal value, decimal min, decimal max, decimal step) => new()
            {
                Value = value,
                Minimum = min,
                Maximum = max,
                Increment = step,
                IsEnabled = !target.isReadOnly
            };

            void RefreshObjects() => objects.ItemsSource = draft.objects.Select(sprite => sprite.assetPath.localPath).ToArray();

            void RefreshPages()
            {
                pages.ItemsSource = atlas.pages.Select((page, index) => $"Page {index + 1} · {page.x} × {page.y}").ToArray();
                pages.SelectedIndex = atlas.pages.Length > 0 ? 0 : -1;
            }

            void ClearImage()
            {
                (image.Source as IDisposable)?.Dispose();
                image.Source = null;
            }

            void RefreshImage()
            {
                ClearImage();
                int page = pages.SelectedIndex;
                regions.Text = string.Empty;
                if (page < 0 || page >= atlas.pages.Length)
                {
                    return;
                }
                try
                {
                    using ArtifactLease lease = Assets.AcquireArtifact(
                        atlas.identity.persistentID, SpriteAtlasAsset.GetSlot(page).sourceOutputName
                    );
                    using Stream stream = lease.OpenRead();
                    image.Source = new Bitmap(stream);
                    regions.Text = string.Join(
                        "\n",
                        atlas.placements.Where(entry => entry.page == page)
                            .Select(entry => $"{entry.spriteID:D} · {entry.rect.width} × {entry.rect.height}")
                    );
                }
                catch (IOException error)
                {
                    status.Text = error.Message;
                }
            }
        });
    }

    private static string? Token(AssetObject? asset)
        => asset is null ? null : $"asset/{asset.identity.persistentID:D}/{EditorAssets.CaptureProperties(asset).stableTypeID:D}";

    private static TAsset? Resolve<TAsset>(string? token) where TAsset : AssetObject
        => token?.Split('/') is ["asset", var identity, _]
           && Guid.TryParse(identity, out Guid id) && Assets.TryLoad(id, out TAsset? asset)
            ? asset
            : null;
}
