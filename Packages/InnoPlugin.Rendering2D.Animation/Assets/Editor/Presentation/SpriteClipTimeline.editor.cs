using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Inno.Plugin.Rendering2D.Animation;

internal sealed class SpriteClipTimeline(SpriteClip2D clip) : Control
{
    private const double INSET = 16;
    private const double RULER_HEIGHT = 25;
    private const double KEY_DRAG_THRESHOLD = 4;

    private readonly SpriteKey2D[] m_keys = clip.keys
        .Where(key => key.frame >= 0 && key.frame < clip.frameCount)
        .OrderBy(key => key.frame)
        .ToArray();

    private readonly int m_lastFrame = clip.frameCount - 1;
    private IPointer? m_pointer;
    private bool m_showExposure;
    private int m_frame;
    private Guid m_selectedKey;
    private SpriteKey2D? m_dragKey;
    private double m_pressX;
    private int m_dragFrame;
    private bool m_dragging;

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width <= 2 * INSET || height <= RULER_HEIGHT)
        {
            return;
        }

        IBrush surface = Brush("EditorCanvasBrush", Brushes.DimGray);
        IBrush grid = Brush("EditorCanvasGridBrush", Brushes.Gray);
        IBrush text = Brush("EditorSecondaryTextBrush", Brushes.White);
        IBrush keyBrush = Brush("EditorSecondaryTextBrush", Brushes.LightGray);
        IBrush accent = Brush("EditorFocusBrush", Brushes.CornflowerBlue);
        var gridLine = new Pen(grid);
        context.FillRectangle(surface, new Rect(Bounds.Size));
        context.DrawLine(gridLine, new Point(0, RULER_HEIGHT), new Point(width, RULER_HEIGHT));

        using IDisposable clipping = context.PushClip(new Rect(Bounds.Size));
        double availableWidth = width - 2 * INSET;
        int tickCount = Math.Max(1, (int)(availableWidth / 58d));
        long tickSpacing = Math.Max(1, (long)Math.Ceiling((double)m_lastFrame / tickCount));
        for (long frame = 0; frame <= m_lastFrame; frame += tickSpacing)
        {
            double x = Position((int)frame);
            var label = new FormattedText(
                frame.ToString(CultureInfo.CurrentCulture),
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                11,
                text
            );
            context.DrawText(label, new Point(x + 3, 5));
            context.DrawLine(gridLine, new Point(x, RULER_HEIGHT - 6), new Point(x, height));
        }

        if (m_showExposure)
        {
            for (int index = 0; index < m_keys.Length; index++)
            {
                SpriteKey2D key = m_keys[index];
                if (key.sprite is not { isMissing: false })
                {
                    continue;
                }
                double start = Position(key.frame);
                double end = index + 1 < m_keys.Length ? Position(m_keys[index + 1].frame) : width - INSET + 5;
                context.FillRectangle(keyBrush, new Rect(start, RULER_HEIGHT + 10, Math.Max(0, end - start - 1), 9));
            }
        }
        else
        {
            foreach (SpriteKey2D key in m_keys)
            {
                bool dragging = m_dragging && key.id == m_dragKey?.id;
                var center = new Point(Position(dragging ? m_dragFrame : key.frame), (height + RULER_HEIGHT) * 0.5);
                using IDisposable rotation = context.PushTransform(
                    Matrix.CreateTranslation(-center.X, -center.Y)
                    * Matrix.CreateRotation(Math.PI / 4d)
                    * Matrix.CreateTranslation(center.X, center.Y)
                );
                context.FillRectangle(
                    key.id == m_selectedKey ? accent : keyBrush,
                    new Rect(center.X - 4, center.Y - 4, 8, 8)
                );
            }
        }
        double playhead = Position(m_dragging ? m_dragFrame : m_frame);
        context.DrawLine(new Pen(accent), new Point(playhead, 0), new Point(playhead, height));
        context.FillRectangle(accent, new Rect(playhead - 3, 0, 7, 4));
    }

    internal bool showExposure
    {
        get => m_showExposure;
        set
        {
            CancelGesture();
            m_showExposure = value;
            InvalidateVisual();
        }
    }

    internal event Action<int>? scrubbed;
    internal event Action<Guid>? selected;
    internal event Action<Guid, int>? moved;
    internal event Action? deleteRequested;
    internal event Action? addRequested;

    protected override void OnPointerPressed(PointerPressedEventArgs args)
    {
        base.OnPointerPressed(args);
        if (m_pointer is not null || !args.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            || Bounds.Width <= 2 * INSET
        ) {
            return;
        }

        _ = Focus();
        Point point = args.GetPosition(this);
        m_pressX = point.X;
        m_pointer = args.Pointer;
        m_pointer.Capture(this);
        if (!m_showExposure && point.Y >= RULER_HEIGHT
            && Math.Abs(point.Y - (Bounds.Height + RULER_HEIGHT) * 0.5) <= 10
        ) {
            double distance = 7d;
            foreach (SpriteKey2D key in m_keys)
            {
                double gap = Math.Abs(Position(key.frame) - point.X);
                if (gap < distance)
                {
                    m_dragKey = key;
                    distance = gap;
                }
            }
        }

        if (m_dragKey is { } chosen)
        {
            m_dragFrame = chosen.frame;
            selected?.Invoke(chosen.id);
        }
        else
        {
            scrubbed?.Invoke(FrameAt(point.X));
        }
        args.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs args)
    {
        base.OnPointerMoved(args);
        if (args.Pointer == m_pointer)
        {
            UpdateGesture(args.GetPosition(this).X);
            args.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs args)
    {
        base.OnPointerReleased(args);
        if (args.Pointer == m_pointer)
        {
            UpdateGesture(args.GetPosition(this).X);
            SpriteKey2D? key = m_dragKey;
            bool commit = m_dragging;
            int destination = m_dragFrame;
            CancelGesture();
            if (commit && key is { } dragged && destination != dragged.frame)
            {
                moved?.Invoke(dragged.id, destination);
            }
            args.Handled = true;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs args)
    {
        base.OnPointerCaptureLost(args);
        if (args.Pointer == m_pointer)
        {
            CancelGesture();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        CancelGesture();
        base.OnDetachedFromVisualTree(args);
    }

    protected override void OnKeyDown(KeyEventArgs args)
    {
        base.OnKeyDown(args);
        if (args.Key == Key.Escape && m_pointer is not null)
        {
            CancelGesture();
        }
        else if (m_pointer is null && args.Key is Key.Delete or Key.Back && m_selectedKey != Guid.Empty)
        {
            deleteRequested?.Invoke();
        }
        else if (m_pointer is null && args.Key == Key.K)
        {
            addRequested?.Invoke();
        }
        else
        {
            return;
        }
        args.Handled = true;
    }

    internal void Update(
        int frame,
        Guid key
    ) {
        if (m_frame != frame || m_selectedKey != key)
        {
            m_frame = frame;
            m_selectedKey = key;
            InvalidateVisual();
        }
    }

    private void UpdateGesture(double x)
    {
        if (m_dragKey is not { } key)
        {
            scrubbed?.Invoke(FrameAt(x));
            return;
        }
        if (m_dragging || Math.Abs(x - m_pressX) >= KEY_DRAG_THRESHOLD)
        {
            m_dragging = true;
            int destination = FrameAt(Position(key.frame) + x - m_pressX);
            if (destination != m_dragFrame)
            {
                m_dragFrame = destination;
                InvalidateVisual();
            }
        }
    }

    private void CancelGesture()
    {
        IPointer? pointer = m_pointer;
        m_pointer = null;
        m_dragKey = null;
        bool dragging = m_dragging;
        m_dragging = false;
        if (pointer?.Captured == this)
        {
            pointer.Capture(null);
        }
        if (dragging)
        {
            InvalidateVisual();
        }
    }

    private int FrameAt(double x)
    {
        double width = Math.Max(1, Bounds.Width - 2 * INSET);
        double fraction = Math.Clamp((x - INSET) / width, 0d, 1d);
        return (int)Math.Round(fraction * m_lastFrame, MidpointRounding.AwayFromZero);
    }

    private double Position(int frame) => INSET + (Bounds.Width - 2 * INSET) * frame / Math.Max(1, m_lastFrame);

    private IBrush Brush(
        string key,
        IBrush fallback
    ) => this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : fallback;
}
