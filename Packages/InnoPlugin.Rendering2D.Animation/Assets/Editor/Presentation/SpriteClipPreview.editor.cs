using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using InnoEngine.Assets;
using InnoEngine.Rendering;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

internal sealed class SpriteClipPreview : StackPanel, IDisposable
{
    private readonly SpriteClip2D m_clip;
    private readonly Action<Action> m_submit;
    private readonly Stopwatch m_clock = new();
    private readonly DispatcherTimer m_timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly SpriteImage m_image = new() { Height = 176 };
    private readonly Button m_play = new() { Content = "Play" };
    private readonly TextBlock m_status = new() { TextWrapping = TextWrapping.Wrap };
    private int m_startFrame;
    private int m_frame = -1;
    private bool m_refreshQueued;
    private bool m_disposed;

    internal SpriteClipPreview(
        SpriteClip2D clip,
        Action<Action> submit,
        int frame
    ) {
        m_clip = clip;
        m_submit = submit;
        Spacing = 6;
        Button previous = TransportButton("‹", "Previous frame", () => Seek(Math.Max(0, m_frame - 1)));
        Button stop = TransportButton("Stop", "Stop", () => Seek(0));
        Button next = TransportButton("›", "Next frame", () => Seek(Math.Min(m_clip.frameCount - 1, m_frame + 1)));
        this.transport = new WrapPanel
        {
            ItemSpacing = 6,
            LineSpacing = 6,
            Children = { previous, m_play, stop, next }
        };
        var surface = new Border { Child = m_image, ClipToBounds = true };
        surface[!Border.BackgroundProperty] = new DynamicResourceExtension("EditorCanvasBrush");
        AutomationProperties.SetName(m_image, "Sprite preview");
        RenderOptions.SetBitmapInterpolationMode(m_image, BitmapInterpolationMode.None);
        Children.Add(surface);
        Children.Add(m_status);
        m_play.Click += TogglePlayback;
        m_timer.Tick += Advance;
        SetFrame(frame);
    }

    public void Dispose()
    {
        m_disposed = true;
        m_timer.Stop();
        m_timer.Tick -= Advance;
        m_play.Click -= TogglePlayback;
        m_image.Dispose();
    }

    internal Control transport { get; }

    internal event Action<int>? frameChanged;

    internal void Seek(int frame)
    {
        Pause();
        SetFrame(frame);
    }

    private void TogglePlayback(
        object? sender,
        RoutedEventArgs args
    ) {
        if (m_timer.IsEnabled)
        {
            Pause();
            return;
        }
        if (!m_clip.loop && m_frame == m_clip.frameCount - 1)
        {
            SetFrame(0);
        }
        m_startFrame = m_frame;
        m_clock.Restart();
        m_timer.Start();
        m_play.Content = "Pause";
    }

    private void Advance(
        object? sender,
        EventArgs args
    ) {
        double frame = m_startFrame + m_clock.Elapsed.TotalSeconds * m_clip.sampleRate;
        if (m_clip.loop)
        {
            frame %= m_clip.frameCount;
        }
        else if (frame >= m_clip.frameCount)
        {
            frame = m_clip.frameCount - 1;
            Pause();
        }
        SetFrame((int)frame);
    }

    private void Pause()
    {
        m_clock.Stop();
        m_timer.Stop();
        m_play.Content = "Play";
    }

    private void SetFrame(int frame)
    {
        if (m_frame == frame)
        {
            return;
        }
        m_frame = frame;
        frameChanged?.Invoke(frame);
        if (m_refreshQueued)
        {
            return;
        }
        m_refreshQueued = true;
        m_submit(Refresh);
    }

    private void Refresh()
    {
        m_refreshQueued = false;
        if (m_disposed)
        {
            return;
        }
        SpriteAsset? sprite = m_clip.Sample((m_frame + 0.5d) / m_clip.sampleRate);
        string description = "No Sprite";
        if (sprite is { isMissing: false })
        {
            description = m_image.Show(sprite) ? Path.GetFileName(sprite.assetPath.localPath) : "Sprite image unavailable";
        }
        else
        {
            m_image.Clear();
        }
        m_status.Text = $"Frame {m_frame} · {description}";
    }

    private static Button TransportButton(
        string caption,
        string name,
        Action execute
    ) {
        var button = new Button { Content = caption };
        ToolTip.SetTip(button, name);
        AutomationProperties.SetName(button, name);
        button.Click += (
            _,
            _
        ) => execute();
        return button;
    }

    internal sealed class SpriteImage : Control, IDisposable
    {
        private Bitmap? m_bitmap;
        private Guid m_textureID;
        private long m_contentVersion;
        private Rect m_region;

        public override void Render(DrawingContext context)
        {
            if (m_bitmap is not { } bitmap || m_region.Width <= 0 || m_region.Height <= 0)
            {
                return;
            }
            double scale = Math.Min(Bounds.Width / m_region.Width, Bounds.Height / m_region.Height);
            var size = new Size(m_region.Width * scale, m_region.Height * scale);
            var destination = new Rect(new Point((Bounds.Width - size.Width) / 2d, (Bounds.Height - size.Height) / 2d), size);
            context.DrawImage(bitmap, m_region, destination);
        }

        public void Dispose() => Clear();

        internal bool Show(SpriteAsset sprite)
        {
            if (!Assets.TryLoad(sprite.textureID, out TextureAsset? texture) || texture is not { isMissing: false })
            {
                Clear();
                return false;
            }
            if (m_bitmap is null || m_textureID != sprite.textureID || m_contentVersion != texture.contentVersion)
            {
                Clear();
                try
                {
                    using ArtifactLease lease = Assets.AcquireArtifact(sprite.textureID, "source");
                    using Stream stream = lease.OpenRead();
                    m_bitmap = new Bitmap(stream);
                    m_textureID = sprite.textureID;
                    m_contentVersion = texture.contentVersion;
                }
                catch (Exception error) when (error is IOException or ArgumentException or FormatException
                                              or InvalidOperationException or KeyNotFoundException)
                {
                    return false;
                }
            }
            double xScale = m_bitmap.Size.Width / m_bitmap.PixelSize.Width;
            double yScale = m_bitmap.Size.Height / m_bitmap.PixelSize.Height;
            m_region = new Rect(
                sprite.rect.x * xScale,
                sprite.rect.y * yScale,
                Math.Max(0, sprite.rect.width) * xScale,
                Math.Max(0, sprite.rect.height) * yScale
            ).Intersect(new Rect(m_bitmap.Size));
            InvalidateVisual();
            return m_region.Width > 0 && m_region.Height > 0;
        }

        internal void Clear()
        {
            m_bitmap?.Dispose();
            m_bitmap = null;
            m_region = default;
            InvalidateVisual();
        }
    }
}
