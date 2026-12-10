using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using InnoEditor.Aavalonia;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using InnoEngine.Rendering;
using RectInt = InnoEngine.Mathematics.RectInt;
using Vector2 = InnoEngine.Mathematics.Vector2;
using Vector4 = InnoEngine.Mathematics.Vector4;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Edits the detached Sprite regions of the currently selected texture.
/// </summary>
[EditorPanel(ID, "Sprite Editor", order: 300, defaultOpen: false, menuPath: "Authoring")]
public sealed class SpriteEditorPanel : EditorContentPanel
{
    /// <summary>
    /// Identifies the dockable Sprite Editor.
    /// </summary>
    public const string ID = "rendering2d.sprites.editor";

    /// <inheritdoc/>
    public override System.Numerics.Vector2 initialSize => new(900, 600);

    /// <inheritdoc/>
    public override bool fillsPanel => true;

    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorContext context
    ) => content.AddView<Control>(submit => new Workspace(context, submit));

    private sealed class Workspace : ContentControl, IDisposable
    {
        private readonly EditorContext m_context;
        private readonly Action<Action> m_submit;
        private readonly DispatcherTimer m_timer = new() { Interval = TimeSpan.FromMilliseconds(150) };
        private readonly List<object> m_targets = [];
        private bool m_refreshPending;
        private AssetPath? m_path;
        private ulong? m_version;
        private Bitmap? m_image;

        internal Workspace(
            EditorContext context,
            Action<Action> submit
        ) {
            m_context = context;
            m_submit = submit;
            m_timer.Tick += QueueRefresh;
            m_timer.Start();
            QueueRefresh(this, EventArgs.Empty);
        }

        private void QueueRefresh(
            object? sender,
            EventArgs args
        ) {
            if (m_refreshPending)
            {
                return;
            }
            m_refreshPending = true;
            m_submit(() =>
            {
                m_refreshPending = false;
                Refresh();
            });
        }

        private void Refresh()
        {
            EditorSelectionSnapshot selection = m_context.queries.GetSelection();
            if (m_version == selection.version)
            {
                return;
            }
            m_version = selection.version;
            selection.CopyTargets(m_context, m_targets);
            AssetPath? path = m_targets.LastOrDefault() switch
            {
                TextureAsset texture => texture.assetPath,
                AssetFileEntry { extension: ".png" } entry => entry.assetPath,
                SpriteAsset sprite => sprite.assetPath,
                _ => null
            };
            m_targets.Clear();
            if (path == m_path && Content is not null)
            {
                return;
            }
            m_path = path;
            Content = null;
            m_image?.Dispose();
            m_image = null;
            if (path is not { } source || !string.Equals(Path.GetExtension(source.localPath), ".png", StringComparison.OrdinalIgnoreCase)
                || !Assets.TryLoad(source, out TextureAsset? selected) || selected is null)
            {
                Content = new TextBlock
                {
                    Text = "Select a PNG texture or a Sprite in the Project browser.",
                    TextWrapping = TextWrapping.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(12)
                };
                return;
            }

            using ArtifactLease lease = Assets.AcquireArtifact(selected.identity.persistentID, "source");
            using Stream bytes = lease.OpenRead();
            m_image = new Bitmap(bytes);
            Content = Build(source, m_image);
        }

        private Control Build(
            AssetPath path,
            Bitmap image
        ) {
            AssetImportSettingsSnapshot snapshot = EditorAssets.GetChildSettings(path, SpriteChildContributor.ID);
            SpriteTextureSettings settings = snapshot.value as SpriteTextureSettings ?? new SpriteTextureSettings();
            bool writable = path.source == AssetSourceID.project;
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var canvas = new SpriteCanvas(image) { Focusable = true, OutlineEdited = MarkEdited };
            var list = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Select Sprite" };
            var fields = new StackPanel { Spacing = 5 };
            var mode = new ComboBox { ItemsSource = new[] { "Sprite Editor", "Custom Outline" }, SelectedIndex = 0 };
            var generateOutline = new Button { Content = "Generate Outline", IsVisible = false };
            SpriteRegion whole = WholeRegion();
            SpriteRegion[] activeRegions = settings.regions;
            var slice = new ComboBox
            {
                ItemsSource = new[] { "Automatic", "Grid by Cell Size", "Grid by Count" },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                SelectedIndex = 0
            };
            var horizontal = new NumericUpDown { Minimum = 1, Maximum = image.PixelSize.Width };
            var vertical = new NumericUpDown { Minimum = 1, Maximum = image.PixelSize.Height };
            var horizontalLabel = new TextBlock();
            var verticalLabel = new TextBlock();
            var dimensions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8 };
            var verticalField = new StackPanel { Spacing = 4, Children = { verticalLabel, vertical } };
            dimensions.Children.Add(new StackPanel { Spacing = 4, Children = { horizontalLabel, horizontal } });
            Grid.SetColumn(verticalField, 1);
            dimensions.Children.Add(verticalField);
            var generate = new Button { Content = "Slice", IsEnabled = writable, HorizontalAlignment = HorizontalAlignment.Right };
            var sliceFeedback = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false };
            var sliceOptions = new Flyout
            {
                Placement = PlacementMode.BottomEdgeAlignedLeft,
                Content = new StackPanel
                {
                    Width = 250,
                    Spacing = 8,
                    Children =
                    {
                        AvaloniaInspectorControls.CreateRow<Control>("Type", slice),
                        dimensions,
                        sliceFeedback,
                        generate
                    }
                }
            };
            var sliceButton = new Button { Content = "Slice", IsEnabled = writable, Flyout = sliceOptions };
            var manual = new Button { Content = "Add Region", IsEnabled = writable };
            var delete = new Button { Content = "Delete Region" };
            var fit = new Button { Content = "Fit" };
            var apply = new Button { Content = "Apply", IsEnabled = writable };
            apply.Classes.Add("accent");
            var revert = new Button { Content = "Revert", IsEnabled = writable };
            var tools = new WrapPanel
            {
                ItemSpacing = 6,
                LineSpacing = 4,
                Children = { mode, sliceButton, manual, delete, generateOutline, fit }
            };
            var persistence = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { revert, apply } };
            var toolbar = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 8,
                Margin = new Thickness(8),
                Children = { tools, persistence }
            };
            Grid.SetColumn(persistence, 1);

            var details = new StackPanel { Spacing = 6, Children = { list, fields } };
            var regionInspector = new Border
            {
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(10),
                Padding = new Thickness(8),
                MinWidth = 200,
                MaxWidth = 280,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Child = new ScrollViewer { Content = details }
            };
            regionInspector[!Border.BackgroundProperty] = new DynamicResourceExtension("EditorPopupBrush");
            regionInspector[!Border.BorderBrushProperty] = new DynamicResourceExtension("EditorControlBorderBrush");

            var viewport = new Grid { RowDefinitions = new RowDefinitions("*,3*"), Children = { canvas, regionInspector } };
            Grid.SetRowSpan(canvas, 2);
            Grid.SetRow(regionInspector, 1);
            var footer = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 12,
                Margin = new Thickness(8, 5),
                Children =
                {
                    new TextBlock { Text = $"{image.PixelSize.Width} × {image.PixelSize.Height} px" },
                    status
                }
            };
            Grid.SetColumn(status, 1);
            var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Children = { toolbar, viewport, footer } };
            Grid.SetRow(viewport, 1);
            Grid.SetRow(footer, 2);

            UpdateSliceFields();
            RefreshRegions(settings.regions.FirstOrDefault()?.id ?? Guid.Empty);
            mode.SelectionChanged += (
                _,
                _
            ) =>
            {
                bool outlineMode = mode.SelectedIndex == 1;
                canvas.OutlineMode = outlineMode;
                canvas.EditOutline = outlineMode && writable;
                sliceButton.IsVisible = manual.IsVisible = delete.IsVisible = !outlineMode;
                generateOutline.IsVisible = outlineMode;
                RefreshRegions(canvas.Selection?.id ?? Guid.Empty);
                status.Text = string.Empty;
            };
            generateOutline.Click += (
                _,
                _
            ) => m_submit(() =>
            {
                if (canvas.Selection is not { } region) return;
                try
                {
                    region.outlines = SpriteSlicing.GenerateOutlines(ReadSource(), region.rect);
                    canvas.ResetVertex();
                    status.Text = region.outlines.Length == 0 ? "This Sprite has no opaque pixels." : "Unapplied changes.";
                }
                catch (InvalidDataException error)
                {
                    status.Text = error.Message;
                }
            });
            list.SelectionChanged += (
                _,
                _
            ) => ShowSelection();
            canvas.Pick = point =>
            {
                int picked = Array.FindLastIndex(
                    activeRegions,
                    region => point.X >= region.rect.left && point.X < region.rect.right
                              && point.Y >= region.rect.top && point.Y < region.rect.bottom
                );
                if (picked >= 0)
                {
                    list.SelectedIndex = picked;
                }
            };
            slice.SelectionChanged += (
                _,
                _
            ) => UpdateSliceFields();
            fit.Click += (
                _,
                _
            ) => canvas.Fit();
            generate.Click += (
                _,
                _
            ) => m_submit(() =>
            {
                int x = (int)(horizontal.Value ?? 1);
                int y = (int)(vertical.Value ?? 1);
                try
                {
                    IEnumerable<RectInt> rectangles = slice.SelectedIndex switch
                    {
                        1 => SpriteSlicing.GridBySize(image.PixelSize.Width, image.PixelSize.Height, x, y),
                        2 => SpriteSlicing.GridByCount(image.PixelSize.Width, image.PixelSize.Height, x, y),
                        _ => SpriteSlicing.Automatic(ReadSource())
                    };
                    settings.regions = SpriteSlicing.Reconcile(
                        rectangles, settings.regions, Path.GetFileNameWithoutExtension(path.localPath), settings.pivot
                    );
                    RefreshRegions(canvas.Selection?.id ?? settings.regions.FirstOrDefault()?.id ?? Guid.Empty);
                    sliceOptions.Hide();
                    sliceFeedback.IsVisible = false;
                    MarkEdited();
                }
                catch (InvalidDataException error)
                {
                    sliceFeedback.Text = error.Message;
                    sliceFeedback.IsVisible = true;
                }
            });
            manual.Click += (
                _,
                _
            ) =>
            {
                var region = new SpriteRegion
                {
                    id = Guid.NewGuid(),
                    name = Path.GetFileNameWithoutExtension(path.localPath) + "_" + (settings.regions.Length + 1),
                    rect = new RectInt(0, 0, image.PixelSize.Width, image.PixelSize.Height)
                };
                settings.regions = [..settings.regions, region];
                RefreshRegions(region.id);
                MarkEdited();
            };
            delete.Click += (
                _,
                _
            ) =>
            {
                if (canvas.Selection is { } region)
                {
                    settings.regions = settings.regions.Where(item => item.id != region.id).ToArray();
                    RefreshRegions(settings.regions.FirstOrDefault()?.id ?? Guid.Empty);
                    MarkEdited();
                }
            };
            apply.Click += (
                _,
                _
            ) => m_submit(() =>
            {
                if (settings.mode == SpriteImportMode.Single && canvas.OutlineMode)
                {
                    settings.singleOutlines = whole.outlines;
                }
                else
                {
                    settings.mode = SpriteImportMode.Multiple;
                }
                try
                {
                    bool imported = EditorAssets.SaveChildSettings(path, SpriteChildContributor.ID, settings, snapshot.fingerprint);
                    snapshot = EditorAssets.GetChildSettings(path, SpriteChildContributor.ID);
                    status.Text = imported ? "Sprite regions applied." : "Import failed. The previous sprites remain available.";
                }
                catch (InvalidOperationException error)
                {
                    status.Text = error.Message;
                }
            });
            revert.Click += (
                _,
                _
            ) => m_submit(() =>
            {
                snapshot = EditorAssets.GetChildSettings(path, SpriteChildContributor.ID);
                settings = snapshot.value as SpriteTextureSettings ?? new SpriteTextureSettings();
                whole = WholeRegion();
                RefreshRegions(canvas.Selection?.id ?? Guid.Empty);
                status.Text = string.Empty;
            });
            return grid;

            void MarkEdited() => status.Text = "Unapplied changes.";

            SpriteRegion WholeRegion() => new()
            {
                name = Path.GetFileNameWithoutExtension(path.localPath),
                rect = new RectInt(0, 0, image.PixelSize.Width, image.PixelSize.Height),
                pivot = settings.pivot,
                outlines = settings.singleOutlines
            };

            void UpdateSliceFields()
            {
                bool byCount = slice.SelectedIndex == 2;
                dimensions.IsVisible = slice.SelectedIndex != 0;
                horizontalLabel.Text = byCount ? "Columns" : "Width";
                verticalLabel.Text = byCount ? "Rows" : "Height";
                horizontal.Value = byCount ? 1 : Math.Min(32, image.PixelSize.Width);
                vertical.Value = byCount ? 1 : Math.Min(32, image.PixelSize.Height);
                sliceFeedback.IsVisible = false;
            }

            byte[] ReadSource()
            {
                if (!Assets.TryLoad(path, out TextureAsset? source) || source is null)
                {
                    throw new InvalidDataException("The source texture is unavailable.");
                }
                using ArtifactLease lease = Assets.AcquireArtifact(source.identity.persistentID, "source");
                return lease.ReadAllBytes();
            }

            void RefreshRegions(Guid selected)
            {
                activeRegions = canvas.OutlineMode && settings.mode == SpriteImportMode.Single ? [whole] : settings.regions;
                list.ItemsSource = activeRegions.Select(region => region.name).ToArray();
                int index = Array.FindIndex(activeRegions, region => region.id == selected);
                list.SelectedIndex = index < 0 && activeRegions.Length > 0 ? 0 : index;
                canvas.Regions = activeRegions;
                ShowSelection();
            }

            void ShowSelection()
            {
                int index = list.SelectedIndex;
                canvas.Selection = index >= 0 && index < activeRegions.Length ? activeRegions[index] : null;
                canvas.ResetVertex();
                regionInspector.IsVisible = canvas.Selection is not null;
                delete.IsEnabled = writable && canvas.Selection is not null;
                generateOutline.IsEnabled = writable && canvas.Selection is not null;
                fields.Children.Clear();
                if (canvas.Selection is not { } region)
                {
                    return;
                }
                if (canvas.OutlineMode)
                {
                    fields.Children.Add(new TextBlock
                    {
                        Text = "Drag vertices to move them. Double-click an edge to add a vertex, or select a vertex and press Delete to remove it.",
                        TextWrapping = TextWrapping.Wrap
                    });
                    return;
                }
                var name = new TextBox { Text = region.name, IsReadOnly = !writable };
                name.LostFocus += (
                    _,
                    _
                ) =>
                {
                    if (!string.IsNullOrWhiteSpace(name.Text) && region.name != name.Text)
                    {
                        region.name = name.Text;
                        RefreshRegions(region.id);
                        MarkEdited();
                    }
                };
                fields.Children.Add(AvaloniaInspectorControls.CreateRow<Control>("Name", name));
                Number("X", region.rect.x, 0, image.PixelSize.Width - 1, value =>
                    region.rect = new RectInt((int)value, region.rect.y, region.rect.width, region.rect.height));
                Number("Y", region.rect.y, 0, image.PixelSize.Height - 1, value =>
                    region.rect = new RectInt(region.rect.x, (int)value, region.rect.width, region.rect.height));
                Number("Width", region.rect.width, 1, image.PixelSize.Width, value =>
                    region.rect = new RectInt(region.rect.x, region.rect.y, (int)value, region.rect.height));
                Number("Height", region.rect.height, 1, image.PixelSize.Height, value =>
                    region.rect = new RectInt(region.rect.x, region.rect.y, region.rect.width, (int)value));
                Number("Pivot X", (decimal)region.pivot.x, 0, 1, value =>
                    region.pivot = new InnoEngine.Mathematics.Vector2((float)value, region.pivot.y), 0.05m);
                Number("Pivot Y", (decimal)region.pivot.y, 0, 1, value =>
                    region.pivot = new InnoEngine.Mathematics.Vector2(region.pivot.x, (float)value), 0.05m);
                Number("Border Left", (decimal)region.border.x, 0, image.PixelSize.Width, value =>
                    region.border = new Vector4((float)value, region.border.y, region.border.z, region.border.w));
                Number("Border Bottom", (decimal)region.border.y, 0, image.PixelSize.Height, value =>
                    region.border = new Vector4(region.border.x, (float)value, region.border.z, region.border.w));
                Number("Border Right", (decimal)region.border.z, 0, image.PixelSize.Width, value =>
                    region.border = new Vector4(region.border.x, region.border.y, (float)value, region.border.w));
                Number("Border Top", (decimal)region.border.w, 0, image.PixelSize.Height, value =>
                    region.border = new Vector4(region.border.x, region.border.y, region.border.z, (float)value));
            }

            void Number(
                string name,
                decimal value,
                decimal min,
                decimal max,
                Action<decimal> edit,
                decimal increment = 1
            ) {
                var input = new NumericUpDown
                {
                    Minimum = min,
                    Maximum = max,
                    Value = value,
                    Increment = increment,
                    IsEnabled = writable
                };
                input.ValueChanged += (
                    _,
                    change
                ) =>
                {
                    if (change.NewValue is { } number)
                    {
                        edit(number);
                        MarkEdited();
                        canvas.InvalidateVisual();
                    }
                };
                fields.Children.Add(AvaloniaInspectorControls.CreateRow<Control>(name, input));
            }
        }

        public void Dispose()
        {
            m_timer.Stop();
            m_timer.Tick -= QueueRefresh;
            Content = null;
            m_image?.Dispose();
            m_image = null;
        }
    }

    private sealed class SpriteCanvas(Bitmap image) : Control
    {
        private static readonly IBrush SURFACE = new SolidColorBrush(Avalonia.Media.Color.FromRgb(33, 35, 39));
        private static readonly IBrush DARK = new SolidColorBrush(Avalonia.Media.Color.FromRgb(42, 45, 50));
        private static readonly IBrush LIGHT = new SolidColorBrush(Avalonia.Media.Color.FromRgb(57, 60, 66));
        private static readonly Pen OUTLINE = new(Brushes.LightSkyBlue);
        private static readonly Pen SELECTED = new(Brushes.Gold, 2);
        private const double HANDLE_RADIUS = 6;
        private double m_zoom = 1;
        private Avalonia.Vector m_pan;
        private Point? m_drag;
        private (SpriteOutline polygon, int index)? m_vertex;
        private bool m_dragVertex;

        internal SpriteRegion[] Regions { get; set; } = [];
        internal SpriteRegion? Selection { get; set; }
        internal Action<Point>? Pick { get; set; }
        internal Action? OutlineEdited { get; set; }
        internal bool OutlineMode { get; set; }
        internal bool EditOutline { get; set; }

        private double Scale => Math.Clamp(
            Math.Min((Bounds.Width - 32) / image.PixelSize.Width, (Bounds.Height - 32) / image.PixelSize.Height), 0.01, 8
        ) * m_zoom;
        private Point Origin => new Point((Bounds.Width - image.PixelSize.Width * Scale) / 2, (Bounds.Height - image.PixelSize.Height * Scale) / 2) + m_pan;

        internal void ResetVertex()
        {
            m_vertex = null;
            m_dragVertex = false;
            InvalidateVisual();
        }

        internal void Fit()
        {
            m_zoom = 1;
            m_pan = default;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            using var clip = context.PushClip(new Rect(Bounds.Size));
            context.FillRectangle(SURFACE, new Rect(Bounds.Size));
            Point origin = Origin;
            double scale = Scale;
            var textureBounds = new Rect(origin, new Size(image.PixelSize.Width * scale, image.PixelSize.Height * scale));
            using (context.PushClip(textureBounds))
            {
                context.FillRectangle(DARK, textureBounds);
                const int tile = 16;
                for (int y = 0; y < Bounds.Height; y += tile)
                {
                    for (int x = y % (tile * 2); x < Bounds.Width; x += tile * 2)
                    {
                        context.FillRectangle(LIGHT, new Rect(x, y, tile, tile));
                    }
                }
                context.DrawImage(image, textureBounds);
            }
            foreach (SpriteRegion region in Regions)
            {
                RectInt rect = region.rect;
                var box = new Rect(origin.X + rect.x * scale, origin.Y + rect.y * scale, rect.width * scale, rect.height * scale);
                bool selected = ReferenceEquals(region, Selection);
                context.DrawRectangle(null, selected ? SELECTED : OUTLINE, box);
                if (selected && OutlineMode)
                {
                    foreach (SpriteOutline polygon in region.outlines)
                    {
                        for (int i = 0; i < polygon.vertices.Length; i++)
                        {
                            Point vertex = ToCanvas(region, polygon.vertices[i]);
                            Point next = ToCanvas(region, polygon.vertices[(i + 1) % polygon.vertices.Length]);
                            context.DrawLine(OUTLINE, vertex, next);
                        }
                        for (int i = 0; i < polygon.vertices.Length; i++)
                        {
                            IBrush brush = m_vertex == (polygon, i) ? Brushes.Gold : Brushes.LightSkyBlue;
                            context.DrawEllipse(brush, null, ToCanvas(region, polygon.vertices[i]), 3, 3);
                        }
                    }
                }
                else if (selected)
                {
                    var pivot = new Point(box.X + box.Width * region.pivot.x, box.Bottom - box.Height * region.pivot.y);
                    context.DrawEllipse(Brushes.Gold, null, pivot, 3, 3);
                    var border = new Rect(
                        box.X + region.border.x * scale,
                        box.Y + region.border.w * scale,
                        Math.Max(0, box.Width - (region.border.x + region.border.z) * scale),
                        Math.Max(0, box.Height - (region.border.y + region.border.w) * scale)
                    );
                    context.DrawRectangle(null, OUTLINE, border);
                }
            }
        }

        protected override void OnPointerPressed(PointerPressedEventArgs args)
        {
            var point = args.GetCurrentPoint(this);
            if (point.Properties.IsMiddleButtonPressed || point.Properties.IsRightButtonPressed)
            {
                m_drag = point.Position;
                args.Pointer.Capture(this);
            }
            else if (point.Properties.IsLeftButtonPressed)
            {
                if (EditOutline && Selection is { } region && PickVertex(region, point.Position, args.ClickCount == 2))
                {
                    Focus();
                    args.Pointer.Capture(this);
                    m_dragVertex = true;
                    InvalidateVisual();
                }
                else
                {
                    ResetVertex();
                    Avalonia.Vector delta = point.Position - Origin;
                    Pick?.Invoke(new Point(delta.X / Scale, delta.Y / Scale));
                }
            }
            args.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs args)
        {
            if (m_dragVertex && Selection is { } region && m_vertex is { } vertex)
            {
                Vector2 position = ToRegion(region, args.GetPosition(this));
                if (vertex.polygon.vertices[vertex.index] != position)
                {
                    vertex.polygon.vertices[vertex.index] = position;
                    OutlineEdited?.Invoke();
                    InvalidateVisual();
                }
            }
            else if (m_drag is { } previous)
            {
                Point position = args.GetPosition(this);
                m_pan += position - previous;
                m_drag = position;
                InvalidateVisual();
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs args)
        {
            m_drag = null;
            m_dragVertex = false;
            if (args.Pointer.Captured == this)
            {
                args.Pointer.Capture(null);
            }
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs args)
        {
            m_drag = null;
            m_dragVertex = false;
        }

        protected override void OnKeyDown(KeyEventArgs args)
        {
            base.OnKeyDown(args);
            if (EditOutline && args.Key == Key.Delete && m_vertex is { } vertex && vertex.polygon.vertices.Length > 3)
            {
                Vector2[] vertices = vertex.polygon.vertices;
                vertex.polygon.vertices = [..vertices.AsSpan(0, vertex.index), ..vertices.AsSpan(vertex.index + 1)];
                OutlineEdited?.Invoke();
                ResetVertex();
                args.Handled = true;
            }
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs args)
        {
            Point position = args.GetPosition(this);
            Avalonia.Vector offset = (position - Origin) / Scale;
            m_zoom = Math.Clamp(m_zoom * Math.Pow(1.15, args.Delta.Y), 0.1, 32);
            m_pan += position - (Origin + offset * Scale);
            InvalidateVisual();
            args.Handled = true;
        }

        private Point ToCanvas(
            SpriteRegion region,
            Vector2 vertex
        ) => Origin + new Avalonia.Vector((region.rect.x + vertex.x) * Scale, (region.rect.bottom - vertex.y) * Scale);

        private Vector2 ToRegion(
            SpriteRegion region,
            Point position
        ) {
            Avalonia.Vector offset = (position - Origin) / Scale;
            return new Vector2(
                (float)Math.Clamp(offset.X - region.rect.x, 0, region.rect.width),
                (float)Math.Clamp(region.rect.bottom - offset.Y, 0, region.rect.height)
            );
        }

        private bool PickVertex(
            SpriteRegion region,
            Point position,
            bool insert
        ) {
            double nearest = HANDLE_RADIUS * HANDLE_RADIUS;
            m_vertex = null;
            foreach (SpriteOutline polygon in region.outlines)
            {
                for (int i = 0; i < polygon.vertices.Length; i++)
                {
                    Avalonia.Vector delta = position - ToCanvas(region, polygon.vertices[i]);
                    if (delta.SquaredLength < nearest)
                    {
                        nearest = delta.SquaredLength;
                        m_vertex = (polygon, i);
                    }
                }
            }
            if (m_vertex is not null || !insert) return m_vertex is not null;

            Point projection = default;
            foreach (SpriteOutline polygon in region.outlines)
            {
                for (int i = 0; i < polygon.vertices.Length; i++)
                {
                    Point start = ToCanvas(region, polygon.vertices[i]);
                    Avalonia.Vector edge = ToCanvas(region, polygon.vertices[(i + 1) % polygon.vertices.Length]) - start;
                    if (edge.SquaredLength == 0) continue;
                    Avalonia.Vector toPointer = position - start;
                    double t = Math.Clamp((edge.X * toPointer.X + edge.Y * toPointer.Y) / edge.SquaredLength, 0, 1);
                    Point candidate = start + edge * t;
                    Avalonia.Vector delta = candidate - position;
                    double distance = delta.SquaredLength;
                    if (distance < nearest)
                    {
                        nearest = distance;
                        projection = candidate;
                        m_vertex = (polygon, i + 1);
                    }
                }
            }
            if (m_vertex is not { } vertex) return false;
            Vector2[] vertices = vertex.polygon.vertices;
            vertex.polygon.vertices = [
                ..vertices.AsSpan(0, vertex.index), ToRegion(region, projection), ..vertices.AsSpan(vertex.index)
            ];
            OutlineEdited?.Invoke();
            return true;
        }
    }
}
