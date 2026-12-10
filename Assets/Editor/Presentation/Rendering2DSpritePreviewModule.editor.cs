using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Owns generation-scoped sprite previews for mounted 2D authoring controls.
/// </summary>
[EditorModule("rendering2d.sprite-previews", order: 390)]
public sealed class Rendering2DSpritePreviewModule : EditorModule
{
    private readonly HashSet<PreviewState> m_mounted = [];
    private ulong m_nextID;

    internal Control CreateThumbnail(
        IEditorPreviewService previews,
        AvaloniaPreviewControls controls,
        Func<SpriteReference2D> getSprite,
        int size
    ) {
        AvaloniaPreviewControl preview = controls.Create(previews);
        Control view = preview.GetView<Control>();
        view.MaxWidth = size;
        view.Height = size;
        var state = new PreviewState(
            $"rendering2d/sprite/{++m_nextID}",
            previews,
            preview,
            getSprite,
            view
        );

        view.AttachedToVisualTree += (
            _,
            _
        ) => m_mounted.Add(state);
        view.DetachedFromVisualTree += (
            _,
            _
        ) =>
        {
            m_mounted.Remove(state);
            Release(state);
        };
        return view;
    }

    /// <inheritdoc/>
    protected override void OnUpdate(EditorContext context)
    {
        int submitted = 0;
        foreach (PreviewState state in m_mounted.ToArray())
        {
            SpriteReference2D sprite = state.getSprite();
            if (!state.view.IsEffectivelyVisible || state.view.Bounds.Width < 1
                || !sprite.isAssigned || sprite.texture is { isMissing: true } || sprite.atlas is { isMissing: true }
                || submitted >= 128)
            {
                Release(state);
                continue;
            }

            submitted++;
            var composition = SpritePreviewPipeline.CreateThumbnail(
                state.id,
                state.pipeline,
                sprite,
                (int)Math.Ceiling(state.view.Bounds.Width)
            );
            state.submitted = true;
            state.preview.handle = state.previews.TryRender(composition, out EditorPreviewHandle handle) ? handle : default;
        }
    }

    /// <inheritdoc/>
    protected override void OnStop(EditorContext context) => ReleaseAll();

    /// <inheritdoc/>
    protected override void OnDispose() => ReleaseAll();

    private void ReleaseAll()
    {
        foreach (PreviewState state in m_mounted)
            Release(state);
        m_mounted.Clear();
    }

    private static void Release(PreviewState state)
    {
        if (!state.submitted)
            return;
        state.preview.handle = default;
        state.previews.ReleaseRendered(state.id);
        state.submitted = false;
    }

    private sealed class PreviewState(
        string id,
        IEditorPreviewService previews,
        AvaloniaPreviewControl preview,
        Func<SpriteReference2D> getSprite,
        Control view
    ) {
        internal readonly string id = id;
        internal readonly IEditorPreviewService previews = previews;
        internal readonly AvaloniaPreviewControl preview = preview;
        internal readonly Func<SpriteReference2D> getSprite = getSprite;
        internal readonly Control view = view;
        internal readonly RenderPipelineAsset pipeline = new()
        {
            pipelineTypeId = SpritePreviewPipeline.pipelineId
        };
        internal bool submitted;
    }
}
