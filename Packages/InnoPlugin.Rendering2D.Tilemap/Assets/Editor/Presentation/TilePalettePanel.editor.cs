using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Presents Palette assets and the active Scene Tilemap brush.
/// </summary>
[EditorPanel("rendering2d.tilemap.palette-panel", "Tile Palette", order: 310, defaultOpen: false, menuPath: "Authoring")]
public sealed class TilePalettePanel : EditorContentPanel
{
    /// <inheritdoc/>
    public override System.Numerics.Vector2 initialSize => new(620, 480);

    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorContext context
    ) {
        TilePaletteSession state = context.modules.Get<TilePaletteSession>();
        content.AddAssetReference<TilePaletteAsset>("Palette", state.paletteReference, state.SelectPalette);
        content.AddButton("Create Palette", () => state.CreatePalette(context));
        content.AddAssetReference<TileAsset>("Tile", state.tileReference, state.SelectTile);
        content.AddAssetReference<SpriteAsset>("Sprite for a New Tile", state.spriteReference, state.SelectSprite);
        content.AddView<Control>(submit => new PaletteView(context, state, submit));
    }

    private sealed class PaletteView : ContentControl, IDisposable
    {
        private const int WIDTH = 10;
        private const int HEIGHT = 8;
        private readonly TilePaletteSession m_state;
        private readonly Action<Action> m_submit;
        private readonly DispatcherTimer m_timer = new() { Interval = TimeSpan.FromMilliseconds(150) };
        private readonly Button[,] m_buttons = new Button[WIDTH, HEIGHT];
        private readonly Dictionary<Guid, Bitmap> m_bitmaps = [];
        private readonly TextBlock m_status = new() { TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock m_brushLabel = new();
        private readonly TextBlock m_coordinateLabel = new() { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        private readonly ComboBox m_operation;
        private readonly CheckBox m_edit = new() { Content = "Edit Palette" };
        private readonly CheckBox m_showGrid = new() { Content = "Grid", IsChecked = true };
        private readonly Grid m_canvas = new();
        private TilemapCell[]? m_cells;
        private int m_left;
        private int m_bottom;
        private bool m_pending;

        internal PaletteView(
            EditorContext context,
            TilePaletteSession state,
            Action<Action> submit
        ) {
            m_state = state;
            m_submit = submit;

            TileBrushMode[] modes = Enum.GetValues<TileBrushMode>();
            m_operation = new ComboBox
            {
                ItemsSource = new[] { "Pick", "Paint", "Box Fill", "Erase", "Flood Fill", "Select", "Move" },
                SelectedIndex = (int)m_state.mode,
                MinWidth = 110
            };
            m_operation.SelectionChanged += (
                _,
                _
            ) =>
            {
                if (m_operation.SelectedIndex is >= 0 and < 7)
                {
                    TileBrushMode mode = modes[m_operation.SelectedIndex];
                    m_submit(() => m_state.mode = mode);
                }
            };

            var toolbar = new WrapPanel { Children = { m_operation, m_edit, m_showGrid } };
            Button useSelectedTilemap = Command(
                "Use Selected Tilemap",
                () =>
                {
                    List<object> selected = [];
                    context.queries.GetSelection().CopyTargets(context, selected);
                    m_state.target = TilePaletteSession.FindTilemap(selected.LastOrDefault());
                    m_state.Report(m_state.target is null ? "Select a Tilemap in the Hierarchy." : null);
                }
            );
            toolbar.Children.Add(useSelectedTilemap);
            toolbar.Children.Add(Command("Clear Target", () => m_state.target = null));

            m_showGrid.IsCheckedChanged += (
                _,
                _
            ) =>
            {
                Thickness border = m_showGrid.IsChecked == true ? new Thickness(1) : default;
                foreach (Button button in m_buttons)
                {
                    button.BorderThickness = border;
                }
            };

            for (int y = 0; y < HEIGHT; y++)
            {
                m_canvas.RowDefinitions.Add(new RowDefinition(new GridLength(46)));
            }
            for (int x = 0; x < WIDTH; x++)
            {
                m_canvas.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(46)));
                for (int y = 0; y < HEIGHT; y++)
                {
                    int column = x;
                    int row = HEIGHT - 1 - y;
                    var button = new Button
                    {
                        Width = 44,
                        Height = 44,
                        MinWidth = 0,
                        MinHeight = 0,
                        Padding = new Thickness(2),
                        Margin = new Thickness(1),
                        BorderThickness = new Thickness(1),
                        HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        VerticalContentAlignment = VerticalAlignment.Stretch,
                        Background = Brushes.Transparent
                    };
                    button[!BorderBrushProperty] = new DynamicResourceExtension("EditorCanvasGridBrush");
                    button.Click += (
                        _,
                        _
                    ) =>
                    {
                        bool editing = m_edit.IsChecked == true;
                        var address = new GridCell(m_left + column, m_bottom + row);
                        m_submit(() => m_state.ChooseCell(address, editing));
                    };
                    Grid.SetRow(button, y);
                    Grid.SetColumn(button, x);
                    m_buttons[column, row] = button;
                    m_canvas.Children.Add(button);
                }
            }
            var navigation = new WrapPanel();
            navigation.Children.Add(Command("←", () => MovePage(-WIDTH, 0)));
            navigation.Children.Add(Command("→", () => MovePage(WIDTH, 0)));
            navigation.Children.Add(Command("↓", () => MovePage(0, -HEIGHT)));
            navigation.Children.Add(Command("↑", () => MovePage(0, HEIGHT)));
            navigation.Children.Add(m_coordinateLabel);
            var brush = new WrapPanel();
            Button rotateBrush = Command(
                "Rotate",
                () => m_state.brush = m_state.brush with
                {
                    quarterTurns = (m_state.brush.quarterTurns + 1) & 3
                }
            );
            brush.Children.Add(rotateBrush);
            brush.Children.Add(Command("Flip X", () => m_state.brush = m_state.brush with { flipX = !m_state.brush.flipX }));
            brush.Children.Add(Command("Flip Y", () => m_state.brush = m_state.brush with { flipY = !m_state.brush.flipY }));
            var activeBrush = new Expander
            {
                Header = "Active Brush",
                IsExpanded = true,
                Content = new StackPanel { Children = { m_brushLabel, brush } }
            };
            Content = new ScrollViewer
            {
                Content = new StackPanel
                {
                    Margin = new Thickness(10),
                    Spacing = 8,
                    Children = { toolbar, m_canvas, navigation, activeBrush, m_status }
                }
            };
            m_timer.Tick += QueueRefresh;
            m_timer.Start();
            RenderCells();
            Refresh();
        }

        public void Dispose()
        {
            m_timer.Stop();
            m_timer.Tick -= QueueRefresh;
            DisposeImages();
        }

        private Button Command(
            string label,
            Action action
        ) {
            var button = new Button { Content = label };
            button.Click += (
                _,
                _
            ) => m_submit(action);
            return button;
        }

        private void QueueRefresh(
            object? sender,
            EventArgs args
        ) {
            if (!m_pending)
            {
                m_pending = true;
                m_submit(() =>
                {
                    m_pending = false;
                    Refresh();
                });
            }
        }

        private void Refresh()
        {
            TilePaletteAsset? palette = m_state.palette;
            TilemapCell[]? cells = palette?.cells;
            if (!ReferenceEquals(m_cells, cells))
            {
                m_cells = cells;
                RenderCells();
            }
            if (m_operation.SelectedIndex != (int)m_state.mode)
            {
                m_operation.SelectedIndex = (int)m_state.mode;
            }
            m_edit.IsEnabled = palette?.assetPath.source == AssetSourceID.project;
            m_brushLabel.Text = m_state.brush.tile is { } tile
                                ? $"{tile.name}  •  {(m_state.brush.quarterTurns & 3) * 90}°"
                                : "Choose a Tile or a palette cell.";
            m_status.Text = m_state.error ?? (m_state.target is { isDestroyed: false } map
                                              ? $"Active Tilemap: {map.gameObject.name}"
                                              : "Active Tilemap: Hierarchy selection");
        }

        private void MovePage(
            int columns,
            int rows
        ) {
            m_left = (int)Math.Clamp((long)m_left + columns, int.MinValue, int.MaxValue - WIDTH + 1);
            m_bottom = (int)Math.Clamp((long)m_bottom + rows, int.MinValue, int.MaxValue - HEIGHT + 1);
            RenderCells();
        }

        private void RenderCells()
        {
            m_coordinateLabel.Text = $"Cells ({m_left}, {m_bottom}) to ({m_left + (WIDTH - 1)}, {m_bottom + (HEIGHT - 1)})";
            foreach (Button button in m_buttons)
            {
                button.Content = null;
                ToolTip.SetTip(button, null);
            }
            DisposeImages();
            if (m_cells is null)
            {
                return;
            }
            foreach (TilemapCell cell in m_cells)
            {
                long x = (long)cell.x - m_left;
                long y = (long)cell.y - m_bottom;
                if (x is < 0 or >= WIDTH || y is < 0 or >= HEIGHT || cell.z != 0 || cell.tile is not { } tile)
                {
                    continue;
                }
                Button button = m_buttons[x, y];
                button.Content = tile.sprite is { } sprite ? CreateImage(sprite) : new TextBlock { Text = tile.name };
                ToolTip.SetTip(button, $"{tile.name} ({cell.x}, {cell.y})");
            }
        }

        private Control CreateImage(SpriteAsset sprite)
        {
            if (!m_bitmaps.TryGetValue(sprite.textureID, out Bitmap? bitmap))
            {
                try
                {
                    using ArtifactLease lease = Assets.AcquireArtifact(sprite.textureID, "source");
                    using Stream source = lease.OpenRead();
                    bitmap = new Bitmap(source);
                    m_bitmaps.Add(sprite.textureID, bitmap);
                }
                catch (IOException)
                {
                    return new TextBlock { Text = sprite.name };
                }
                catch (InvalidOperationException)
                {
                    return new TextBlock { Text = sprite.name };
                }
            }

            var rect = new PixelRect(sprite.rect.x, sprite.rect.y, sprite.rect.width, sprite.rect.height);
            if (
                rect.X < 0 || rect.Y < 0 || rect.Width <= 0 || rect.Height <= 0
                || rect.X > bitmap.PixelSize.Width - rect.Width || rect.Y > bitmap.PixelSize.Height - rect.Height
            ) {
                return new TextBlock { Text = sprite.name };
            }
            return new Image { Source = new CroppedBitmap(bitmap, rect), Stretch = Stretch.Uniform };
        }

        private void DisposeImages()
        {
            foreach (Bitmap bitmap in m_bitmaps.Values)
            {
                bitmap.Dispose();
            }
            m_bitmaps.Clear();
        }
    }
}
