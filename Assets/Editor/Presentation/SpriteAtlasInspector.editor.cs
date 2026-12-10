using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Provides atlas packing, source slicing, and published page previews.
/// </summary>
/// <param name="previews">
/// Editor-owned texture previews.
/// </param>
/// <param name="controls">
/// Factory for view-lifetime preview surfaces.
/// </param>
[EditorInspector(typeof(SpriteAtlas2DAsset))]
public sealed class SpriteAtlasInspector(
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : Rendering2DDocumentInspector<SpriteAtlas2DAsset>
{
    /// <inheritdoc/>
    protected override void AddReferences(
        EditorPanelContent content,
        Rendering2DDocumentView<SpriteAtlas2DAsset> document,
        SpriteAtlas2DAsset value
    ) {
        for (int i = 0; i < value.sources.Length; i++)
        {
            int index = i;
            SpriteAtlasSource2D source = value.sources[i];
            document.Reference(content, $"Source {i + 1} Texture", source.texture, (asset, next) =>
                ChangeSource(asset, index, item => item with { texture = next }));
            document.Reference(content, $"Source {i + 1} Normal Map", source.normalMap, (asset, next) =>
                ChangeSource(asset, index, item => item with { normalMap = next }));
            document.Reference(content, $"Source {i + 1} Emission Map", source.emissionMap, (asset, next) =>
                ChangeSource(asset, index, item => item with { emissionMap = next }));
        }
    }

    /// <inheritdoc/>
    protected override Control CreateView(
        Rendering2DDocumentView<SpriteAtlas2DAsset> document,
        SpriteAtlas2DAsset value,
        Action<Action> submit
    ) {
        var root = new StackPanel();
        int selectedSource = 0;
        SpriteRegionId selectedSlice = default;
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        Rebuild();
        return root;

        void Rebuild()
        {
            root.Children.Clear();
            var view = new Rendering2DDocumentFields<SpriteAtlas2DAsset>(document, submit);
            root.Children.Add(view.fields);
            view.Section("Packing");
            view.Integer("Maximum Width", value.packing.maximumWidth, (asset, next) => asset.packing = asset.packing with { maximumWidth = next }, 1);
            view.Integer("Maximum Height", value.packing.maximumHeight, (asset, next) => asset.packing = asset.packing with { maximumHeight = next }, 1);
            view.Integer("Padding", value.packing.padding, (asset, next) => asset.packing = asset.packing with { padding = next }, 0);
            view.Integer("Extrude", value.packing.extrude, (asset, next) => asset.packing = asset.packing with { extrude = next }, 0);
            view.Toggle("Allow Rotation", value.packing.allowRotation, (asset, next) => asset.packing = asset.packing with { allowRotation = next });
            view.Toggle("Trim Transparent", value.packing.trimTransparent, (asset, next) => asset.packing = asset.packing with { trimTransparent = next });
            view.Button("Packing Preview", Pack, mutates: false);
            if (status.Parent is Panel old)
                old.Children.Remove(status);
            view.fields.Children.Add(status);
            view.Label($"{value.pages.Length} published pages · {value.regions.Length} published regions");
            view.Section("Sources");
            view.Button("Add Texture Source", () => Change("Add Atlas Source", asset =>
            {
                selectedSource = asset.sources.Length;
                asset.sources = [..asset.sources, new SpriteAtlasSource2D { name = $"Source {selectedSource + 1}" }];
            }));
            if (value.sources.Length > 0)
            {
                selectedSource = Math.Clamp(selectedSource, 0, value.sources.Length - 1);
                var sources = new ComboBox
                {
                    ItemsSource = value.sources.Select((item, index) => item.name ?? $"Source {index + 1}").ToArray(),
                    SelectedIndex = selectedSource
                };
                sources.SelectionChanged += (_, _) =>
                {
                    if (sources.SelectedIndex >= 0)
                    {
                        selectedSource = sources.SelectedIndex;
                        selectedSlice = default;
                        Rebuild();
                    }
                };
                view.Row("Source", sources);
                int sourceIndex = selectedSource;
                SpriteAtlasSource2D source = value.sources[sourceIndex];
                view.Text("Name", source.name, (asset, next) => ChangeSource(asset, sourceIndex, item => item with { name = next }));
                view.Button("Remove Source and Its Slices", () => Change("Remove Atlas Source", asset =>
                {
                    asset.sources = asset.sources.Where((_, index) => index != sourceIndex).ToArray();
                    asset.slices = asset.slices.Where(item => item.sourceIndex != sourceIndex)
                        .Select(item => item.sourceIndex > sourceIndex ? item with { sourceIndex = item.sourceIndex - 1 } : item)
                        .ToArray();
                    selectedSlice = default;
                }));
                if (source.texture is { isMissing: false } texture)
                    AddSliceTools(view, texture, sourceIndex, source.name ?? $"Source {sourceIndex + 1}");
            }

            view.Section("Regions");
            SpriteAtlasSlice2D[] slices = value.slices.Where(slice => slice.sourceIndex == selectedSource).ToArray();
            if (slices.Length == 0)
                return;
            int selectedIndex = Array.FindIndex(slices, item => item.id == selectedSlice);
            if (selectedIndex < 0)
                selectedIndex = 0;
            SpriteAtlasSlice2D slice = slices[selectedIndex];
            selectedSlice = slice.id;
            var regions = new ComboBox { ItemsSource = slices.Select(item => item.name).ToArray(), SelectedIndex = selectedIndex };
            regions.SelectionChanged += (_, _) =>
            {
                if (regions.SelectedIndex >= 0)
                {
                    selectedSlice = slices[regions.SelectedIndex].id;
                    Rebuild();
                }
            };
            view.Row("Slice", regions);
            view.Text("Name", slice.name, (asset, next) => ChangeSlice(asset, item => item with { name = next }));
            view.Integer("X", (int)slice.pixelRect.x, (asset, next) => ChangeSlice(asset, item => item with { pixelRect = item.pixelRect with { x = next } }), 0);
            view.Integer("Y", (int)slice.pixelRect.y, (asset, next) => ChangeSlice(asset, item => item with { pixelRect = item.pixelRect with { y = next } }), 0);
            view.Integer("Width", (int)slice.pixelRect.width, (asset, next) => ChangeSlice(asset, item => item with { pixelRect = item.pixelRect with { width = next } }), 1);
            view.Integer("Height", (int)slice.pixelRect.height, (asset, next) => ChangeSlice(asset, item => item with { pixelRect = item.pixelRect with { height = next } }), 1);
            view.Float("Pivot X", slice.pivot.x, (asset, next) => ChangeSlice(asset, item => item with { pivot = new Vector2(next, item.pivot.y) }), 0, 1);
            view.Float("Pivot Y", slice.pivot.y, (asset, next) => ChangeSlice(asset, item => item with { pivot = new Vector2(item.pivot.x, next) }), 0, 1);
            view.Float("Border Left", slice.borderPixels.X, (asset, next) => ChangeSlice(asset, item => item with { borderPixels = item.borderPixels with { X = next } }), 0);
            view.Float("Border Bottom", slice.borderPixels.Y, (asset, next) => ChangeSlice(asset, item => item with { borderPixels = item.borderPixels with { Y = next } }), 0);
            view.Float("Border Right", slice.borderPixels.Z, (asset, next) => ChangeSlice(asset, item => item with { borderPixels = item.borderPixels with { Z = next } }), 0);
            view.Float("Border Top", slice.borderPixels.W, (asset, next) => ChangeSlice(asset, item => item with { borderPixels = item.borderPixels with { W = next } }), 0);
            view.Button("Rectangle Outline", () => Change("Set Rectangle Outline", asset => ChangeSlice(asset, item => item with
            {
                outline = [Vector2.ZERO, new Vector2(1, 0), Vector2.ONE, new Vector2(0, 1)]
            })));
            view.Button("Automatic Outline", () => Change("Set Automatic Outline", asset => ChangeSlice(asset, item => item with { outline = [] })));
            view.Button("Remove Slice", () => Change("Remove Atlas Slice", asset =>
                asset.slices = asset.slices.Where(item => item.id != selectedSlice).ToArray()));
        }

        void AddSliceTools(
            Rendering2DDocumentFields<SpriteAtlas2DAsset> view,
            TextureAsset texture,
            int sourceIndex,
            string name
        ) {
            view.Section("Slicing");
            var left = LocalInteger("X", 0, 0, texture.width - 1);
            var top = LocalInteger("Y", 0, 0, texture.height - 1);
            var width = LocalInteger("Width", Math.Min(32, texture.width), 1, texture.width);
            var height = LocalInteger("Height", Math.Min(32, texture.height), 1, texture.height);
            view.Button("Slice Grid", () => Change("Slice Atlas Grid", asset => asset.slices = SpriteAtlasSlicing2D.Grid(
                asset.slices, sourceIndex, name, texture.width, texture.height, Get(width), Get(height), new Vector2(0.5f, 0.5f)
            )));
            view.Button("Whole Source", () => AddSlice(new Rect(0, 0, texture.width, texture.height)));
            view.Button("Add Manual Slice", () => AddSlice(new Rect(Get(left), Get(top), Get(width), Get(height))));

            AvaloniaPreviewControl preview = controls.Create(previews);
            Control surface = preview.GetView<Control>();
            surface.Width = Math.Min(320, texture.width);
            surface.Height = texture.height * (surface.Width / texture.width);
            var overlay = new AtlasSliceCanvas(texture, value.slices.Where(item => item.sourceIndex == sourceIndex).ToArray(),
                document.isReadOnly ? null : rect => submit(() => AddSlice(rect)));
            var canvas = new Grid
            {
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                Width = surface.Width,
                Height = surface.Height,
                Children = { surface, overlay }
            };
            surface.AttachedToVisualTree += (_, _) =>
            {
                if (previews.TryGetTexture(texture, out EditorPreviewHandle handle))
                    preview.handle = handle;
            };
            surface.DetachedFromVisualTree += (_, _) => preview.handle = default;
            view.fields.Children.Add(canvas);

            NumericUpDown LocalInteger(
                string label,
                int initial,
                int minimum,
                int maximum
            ) {
                var control = new NumericUpDown { Minimum = minimum, Maximum = maximum, Value = initial, IsEnabled = !document.isReadOnly };
                view.Row(label, control);
                return control;
            }

            void AddSlice(Rect rect)
            {
                if (rect.right > texture.width || rect.bottom > texture.height || rect.width <= 0 || rect.height <= 0)
                {
                    status.Text = "Slice is outside the selected source.";
                    return;
                }
                Change("Add Atlas Slice", asset =>
                {
                    SpriteAtlasSlice2D existing = asset.slices.FirstOrDefault(item =>
                        item.sourceIndex == sourceIndex && item.pixelRect == rect);
                    if (existing.id.isValid)
                    {
                        selectedSlice = existing.id;
                        return;
                    }
                    selectedSlice = SpriteRegionId.Create();
                    asset.slices = [..asset.slices, new SpriteAtlasSlice2D
                    {
                        id = selectedSlice,
                        name = $"{name}_{rect.x}_{rect.y}",
                        sourceIndex = sourceIndex,
                        pixelRect = rect,
                        pivot = new Vector2(0.5f, 0.5f),
                        outline = []
                    }];
                });
            }
        }

        static int Get(NumericUpDown field) => (int)(field.Value ?? field.Minimum);

        void Pack()
        {
            try
            {
                SpriteAtlas2DAsset current = document.Read() ?? value;
                SpriteAtlasPackResult2D result = SpriteAtlasMaxRectsPacker2D.Pack(current.slices.Select(slice =>
                    new SpriteAtlasPackInput2D(slice.id.value, Math.Max(1, (int)slice.pixelRect.width), Math.Max(1, (int)slice.pixelRect.height))), current.packing);
                status.Text = $"{result.placements.Count} regions fit in {result.pages.Count} deterministic pages.";
            }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException)
            {
                status.Text = error.Message;
            }
        }

        void Change(
            string name,
            Action<SpriteAtlas2DAsset> edit
        ) {
            document.Edit(name, edit);
            value = document.Read() ?? value;
            Rebuild();
        }

        void ChangeSlice(
            SpriteAtlas2DAsset asset,
            Func<SpriteAtlasSlice2D, SpriteAtlasSlice2D> edit
        ) {
            int index = Array.FindIndex(asset.slices, item => item.id == selectedSlice);
            if (index >= 0)
                asset.slices[index] = edit(asset.slices[index]);
        }
    }

    private static void ChangeSource(
        SpriteAtlas2DAsset asset,
        int index,
        Func<SpriteAtlasSource2D, SpriteAtlasSource2D> edit
    ) {
        if (index < asset.sources.Length)
            asset.sources[index] = edit(asset.sources[index]);
    }

    private sealed class AtlasSliceCanvas(
        TextureAsset texture,
        SpriteAtlasSlice2D[] slices,
        Action<Rect>? add
    ) : Control
    {
        private Avalonia.Point? m_start;
        private Avalonia.Point m_end;

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            context.FillRectangle(Brushes.Transparent, new Avalonia.Rect(Bounds.Size));
            var outline = new Pen(Brushes.Goldenrod, 1);
            double scaleX = Bounds.Width / texture.width;
            double scaleY = Bounds.Height / texture.height;
            foreach (SpriteAtlasSlice2D slice in slices)
            {
                Rect rect = slice.pixelRect;
                context.DrawRectangle(null, outline, new Avalonia.Rect(
                    rect.x * scaleX, rect.y * scaleY, rect.width * scaleX, rect.height * scaleY
                ));
            }
            if (m_start is { } start)
                context.DrawRectangle(null, new Pen(Brushes.White, 1), new Avalonia.Rect(start, m_end).Normalize());
        }

        protected override void OnPointerPressed(PointerPressedEventArgs args)
        {
            base.OnPointerPressed(args);
            if (add is null || !args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;
            m_start = m_end = args.GetPosition(this);
            args.Pointer.Capture(this);
            args.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs args)
        {
            base.OnPointerMoved(args);
            if (m_start is null)
                return;
            m_end = args.GetPosition(this);
            InvalidateVisual();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs args)
        {
            base.OnPointerReleased(args);
            if (m_start is not { } start || add is null || Bounds.Width <= 0 || Bounds.Height <= 0)
                return;
            m_start = null;
            args.Pointer.Capture(null);
            Avalonia.Rect area = new Avalonia.Rect(start, args.GetPosition(this)).Normalize();
            var rect = new Rect(
                Math.Clamp((int)(area.X * texture.width / Bounds.Width), 0, texture.width),
                Math.Clamp((int)(area.Y * texture.height / Bounds.Height), 0, texture.height),
                (int)(area.Width * texture.width / Bounds.Width),
                (int)(area.Height * texture.height / Bounds.Height)
            );
            add(rect);
            InvalidateVisual();
        }
    }
}
