using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Avalonia.Controls;
using Avalonia.Threading;
using InnoEditor.Aavalonia;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents the shared sprite animation draft in a dockable workspace.
/// </summary>
/// <param name="previews">
/// Editor-owned offscreen rendering.
/// </param>
/// <param name="controls">
/// Factory for view-lifetime preview surfaces.
/// </param>
[EditorPanel("rendering2d.animation", "Sprite Animation", order: 310, defaultOpen: false, menuPath: "Authoring")]
public sealed class SpriteAnimationPanel(
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : AvaloniaViewPanel<Control>
{
    /// <inheritdoc/>
    public override Vector2 initialSize => new(880, 560);

    /// <inheritdoc/>
    protected override Control CreateView(EditorContext context)
        => new Workspace(context, previews, controls);

    private sealed class Workspace : ScrollViewer, IDisposable
    {
        private readonly EditorContext m_context;
        private readonly IEditorPreviewService m_previews;
        private readonly AvaloniaPreviewControls m_controls;
        private readonly DispatcherTimer m_timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly List<object> m_selection = [];
        private ulong? m_version;

        internal Workspace(
            EditorContext context,
            IEditorPreviewService previews,
            AvaloniaPreviewControls controls
        ) {
            m_context = context;
            m_previews = previews;
            m_controls = controls;
            m_timer.Tick += Refresh;
            m_timer.Start();
        }

        private void Refresh(
            object? sender,
            EventArgs args
        ) {
            EditorSelectionSnapshot selection = m_context.queries.GetSelection();
            if (m_version == selection.version)
                return;
            m_version = selection.version;
            selection.CopyTargets(m_context, m_selection);
            object? selected = m_selection.LastOrDefault();
            SpriteAnimation2DAsset? animation = selected switch
            {
                SpriteAnimation2DAsset asset => asset,
                SpriteAnimator2D animator => animator.animation,
                _ => null
            };
            AssetPath? path = animation?.assetPath;
            if (path is null && selected is AssetFileEntry entry
                && string.Equals(entry.extension, ".ispriteanimation2d", StringComparison.OrdinalIgnoreCase))
                path = entry.assetPath;
            m_selection.Clear();
            if (path is not { } source || animation is { isMissing: true })
            {
                Content = new TextBlock { Text = "Select a Sprite Animation asset or a Sprite Animator." };
                return;
            }

            Guid assetID = animation?.identity.persistentID ?? Guid.Empty;
            Guid documentID = source.source == AssetSourceID.project
                ? m_context.documents.Open(source.ToString(), assetID).documentID
                : Guid.Empty;
            var target = new EditorInspectorTarget(assetPath: source, documentID: documentID, assetID: assetID);
            var document = new Rendering2DDocumentView<SpriteAnimation2DAsset>(m_context, target, source);
            Content = document.Read() is { } value
                ? SpriteAnimationInspector.Create(document, value, action => action(), m_previews, m_controls)
                : new TextBlock { Text = "The animation is unavailable." };
        }

        public void Dispose()
        {
            m_timer.Stop();
            m_timer.Tick -= Refresh;
            Content = null;
        }
    }
}
