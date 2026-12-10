using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Inno.Plugin.Rendering2D.Animation;

internal sealed class SpriteClipTimeline(SpriteClip2D clip) : Control
{
    private const double INSET = 16;
    private const double RULER_HEIGHT = 28;

    private readonly SpriteKey2D[] m_keys = clip.keys
        .Where(key => key.frame >= 0 && key.frame < clip.frameCount)
        .OrderBy(key => key.frame)
        .ToArray();

    private readonly int m_lastFrame = clip.frameCount - 1;
    private IPointer? m_pointer;
    private bool m_showExposure;
    private int m_frame;
    private Guid m_selectedKey;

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
        IBrush keyBrush = Brush("EditorGraphTextureBrush", Brushes.Plum);
        IBrush accent = Brush("EditorFocusBrush", Brushes.LightCoral);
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
                var center = new Point(Position(key.frame), (height + RULER_HEIGHT) * 0.5);
                using IDisposable rotation = context.PushTransform(
                    Matrix.CreateTranslation(-center.X, -center.Y)
                    * Matrix.CreateRotation(Math.PI / 4d)
                    * Matrix.CreateTranslation(center.X, center.Y)
                );
                context.FillRectangle(key.id == m_selectedKey ? Brushes.White : keyBrush, new Rect(center.X - 4, center.Y - 4, 8, 8));
            }
        }
        double playhead = Position(m_frame);
        context.DrawLine(new Pen(accent), new Point(playhead, 0), new Point(playhead, height));
    }

    internal bool showExposure
    {
        get => m_showExposure;
        set
        {
            m_showExposure = value;
            InvalidateVisual();
        }
    }

    internal event Action<int>? scrubbed;
    internal event Action<Guid>? selected;

    protected override void OnPointerPressed(PointerPressedEventArgs args)
    {
        base.OnPointerPressed(args);
        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Bounds.Width <= 2 * INSET)
        {
            return;
        }
        Point point = args.GetPosition(this);
        if (!m_showExposure && point.Y >= RULER_HEIGHT)
        {
            SpriteKey2D? hit = null;
            double distance = 7d;
            foreach (SpriteKey2D key in m_keys)
            {
                double gap = Math.Abs(Position(key.frame) - point.X);
                if (gap < distance)
                {
                    hit = key;
                    distance = gap;
                }
            }
            if (hit is { } chosen)
            {
                selected?.Invoke(chosen.id);
                args.Handled = true;
                return;
            }
        }

        m_pointer = args.Pointer;
        m_pointer.Capture(this);
        Seek(point.X);
        args.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs args)
    {
        base.OnPointerMoved(args);
        if (args.Pointer == m_pointer)
        {
            Seek(args.GetPosition(this).X);
            args.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs args)
    {
        base.OnPointerReleased(args);
        if (args.Pointer == m_pointer)
        {
            Seek(args.GetPosition(this).X);
            args.Pointer.Capture(null);
            args.Handled = true;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs args)
    {
        base.OnPointerCaptureLost(args);
        m_pointer = null;
    }

    internal void Update(
        int frame,
        Guid key
    ) {
        m_frame = frame;
        m_selectedKey = key;
        InvalidateVisual();
    }

    private void Seek(double x)
    {
        double width = Bounds.Width - 2 * INSET;
        if (width > 0)
        {
            double fraction = Math.Clamp((x - INSET) / width, 0d, 1d);
            scrubbed?.Invoke((int)Math.Round(fraction * m_lastFrame));
        }
    }

    private double Position(int frame) => INSET + (Bounds.Width - 2 * INSET) * frame / Math.Max(1, m_lastFrame);

    private IBrush Brush(
        string key,
        IBrush fallback
    ) => this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : fallback;
}
