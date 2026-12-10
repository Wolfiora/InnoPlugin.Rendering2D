using System;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Routes engine outputs to active 2D cameras.
/// </summary>
[RenderModelExtension("inno.rendering2d.core.model")]
public sealed class RenderModel2D : IRenderModel
{
    /// <inheritdoc/>
    public bool CanRender(RenderOutputSession session) => OutputRouting2D.Select(session.content, session.id) is not null;

    /// <inheritdoc/>
    public RenderModelOutput Build(RenderOutputSession session)
    {
        Camera2D camera = OutputRouting2D.Select(session.content, session.id)
            ?? throw new InvalidOperationException($"Output '{session.id}' has no active 2D camera.");
        View2D view = OutputRouting2D.CreateView(
            camera.transform.worldPosition,
            camera.transform.worldRotation,
            camera.orthographicSize,
            (float)session.viewport.width / session.viewport.height
        );
        return new RenderModelOutput(
            "2D/" + session.id,
            RenderPipeline2D.pipeline,
            RenderPipeline2D.CreateFrame(session.content, view, camera.background)
        ) { requiresTextureTarget = true };
    }

    /// <inheritdoc/>
    public void Dispose() {}
}
