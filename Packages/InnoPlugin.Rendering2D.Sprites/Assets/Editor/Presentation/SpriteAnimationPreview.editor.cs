using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using InnoEngine.Animation;
using InnoEngine.Assets;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Sprites;

internal sealed class SpriteAnimationPreview : Control
{
    private readonly AnimationAsset m_owner;
    private readonly Func<AnimationExtensionKey?> m_readKey;
    private readonly Action<Action> m_submit;
    private readonly DispatcherTimer m_timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private Bitmap? m_bitmap;
    private AnimationExtensionValue? m_displayedValue;
    private Guid m_textureID;
    private long m_contentVersion;
    private Rect m_region;
    private bool m_refreshQueued;

    internal SpriteAnimationPreview(
        AnimationAsset owner,
        Func<AnimationExtensionKey?> readKey,
        Action<Action> submit
    ) {
        m_owner = owner;
        m_readKey = readKey;
        m_submit = submit;
        AutomationProperties.SetName(this, "Sprite preview");
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
    }

    public override void Render(DrawingContext context)
    {
        if (m_bitmap is not { } bitmap || m_region.Width <= 0 || m_region.Height <= 0)
        {
            return;
        }
        double scale = Math.Min(Bounds.Width / m_region.Width, Bounds.Height / m_region.Height);
        var size = new Size(m_region.Width * scale, m_region.Height * scale);
        var destination = new Rect(
            new Point((Bounds.Width - size.Width) / 2d, (Bounds.Height - size.Height) / 2d),
            size
        );
        context.DrawImage(bitmap, m_region, destination);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        m_timer.Tick += ScheduleRefresh;
        m_timer.Start();
        ScheduleRefresh(this, EventArgs.Empty);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        m_timer.Stop();
        m_timer.Tick -= ScheduleRefresh;
        m_refreshQueued = false;
        m_displayedValue = null;
        Clear();
        base.OnDetachedFromVisualTree(args);
    }

    private void ScheduleRefresh(
        object? sender,
        EventArgs args
    ) {
        if (!m_refreshQueued)
        {
            m_refreshQueued = true;
            m_submit(Refresh);
        }
    }

    private void Refresh()
    {
        m_refreshQueued = false;
        if (!m_timer.IsEnabled)
        {
            return;
        }
        AnimationExtensionValue? value = m_readKey()?.value;
        if (ReferenceEquals(value, m_displayedValue))
        {
            return;
        }
        if (value is null || !SpriteAnimationValue.TryResolve(m_owner, value, out SpriteAsset? sprite) || sprite is null)
        {
            Clear();
            m_displayedValue = null;
        }
        else if (Show(sprite))
        {
            m_displayedValue = value;
        }
        else
        {
            m_displayedValue = null;
        }
    }

    private bool Show(SpriteAsset sprite)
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

    private void Clear()
    {
        m_bitmap?.Dispose();
        m_bitmap = null;
        m_region = default;
        InvalidateVisual();
    }
}
