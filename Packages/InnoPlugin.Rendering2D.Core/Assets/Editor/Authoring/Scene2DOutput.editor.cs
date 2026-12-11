using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Submits the 2D editing camera independently of the Game output.
/// </summary>
[EditorViewportContributorExtension(Scene2DMode.ID, Scene2DMode.ID)]
public sealed class Scene2DOutput : EditorViewportContributor
{
    /// <inheritdoc/>
    public override bool CanContribute(EditorViewportContext context) => Scene2DMode.sessions.ContainsKey(context.viewportID);

    /// <inheritdoc/>
    public override EditorViewportContribution Build(EditorViewportContext context)
    {
        View2D view = Scene2DMode.sessions[context.viewportID].GetView((float)context.pixelWidth / context.pixelHeight);
        return new EditorViewportContribution(
            RenderPipeline2D.CreateFrame(
                CreateOutputSession(context, RenderOutputInput.suspended),
                view,
                context.presentation.backgroundColor,
                routeInput: false
            ),
            RenderPipeline2D.pipeline,
            manipulationSpace: new EditorViewportManipulationSpace(
                view.view,
                view.projection,
                true,
                EditorViewportManipulationPlane.XY
            )
        );
    }

    internal static RenderOutputSession CreateOutputSession(
        EditorViewportContext context,
        RenderOutputInput input
    ) => new(
        context.viewportID,
        context.content,
        new RenderViewport(0, 0, context.pixelWidth, context.pixelHeight),
        context.frameIndex,
        0f,
        context.viewContent,
        input
    );

    /// <inheritdoc/>
    public override void HandlePointer(EditorViewportPointerContext pointer)
    {
        EditorViewportContext context = pointer.viewport;
        View2D view = Scene2DMode.sessions[context.viewportID].GetView((float)context.pixelWidth / context.pixelHeight);
        Matrix worldToClip = view.projection * view.view;
        GameObject? hit = null;
        float best = 12f * 12f;
        foreach (GameScene scene in context.content.GetValues<GameScene>())
        {
        foreach (GameObject owner in scene.GetObjects())
        {
            if (!owner.activeInHierarchy)
            {
                continue;
            }
            Vector3 point = owner.transform.worldPosition;
            Vector4 clip = Vector4.Transform(new Vector4(point.x, point.y, point.z, 1f), worldToClip);
            float dx = ((clip.x + 1f) * 0.5f - pointer.x) * context.pixelWidth;
            float dy = ((1f - clip.y) * 0.5f - pointer.y) * context.pixelHeight;
            float distance = dx * dx + dy * dy;
            if (distance < best)
            {
                hit = owner;
                best = distance;
            }
        }
        }
        _ = context.editor.actions.Execute(
            hit is null
                ? new EditorActionRequest("editor/clear-selection")
                : new EditorActionRequest("editor/select", [EditorObjectReference.Capture(hit)])
        );
    }
}

/// <summary>
/// Uses the primary 2D camera for the Game viewport.
/// </summary>
[EditorViewportContributorExtension("inno.rendering2d.core.game", "inno.editor.viewport.game")]
public sealed class Game2DOutput : EditorViewportContributor
{
    /// <inheritdoc/>
    public override bool CanContribute(EditorViewportContext context)
        => OutputRouting2D.Select(context.content, "primary") is not null;

    /// <inheritdoc/>
    public override EditorViewportContribution Build(EditorViewportContext context)
    {
        Camera2D camera = OutputRouting2D.Select(context.content, "primary")!;
        View2D view = OutputRouting2D.CreateView(
            camera.transform.worldPosition,
            camera.transform.worldRotation,
            camera.orthographicSize,
            (float)context.pixelWidth / context.pixelHeight
        );
        return new EditorViewportContribution(
            RenderPipeline2D.CreateFrame(Scene2DOutput.CreateOutputSession(context, context.input), view, camera.background),
            RenderPipeline2D.pipeline
        );
    }
}
