using InnoEngine.Mathematics;
using InnoEngine.References;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Submits frame-local 2D draws in their resolved order using the engine Render Graph.
/// </summary>
[RenderPipelineExtension(ID)]
public sealed class RenderPipeline2D : RenderPipeline
{
    /// <summary>
    /// Identifies the default 2D pipeline implementation.
    /// </summary>
    public const string ID = "inno.rendering2d.core.pipeline";

    private static readonly RenderDataChannelID CHANNEL = new(ID);
    private static readonly RenderPhaseID PHASE = new(ID);

    /// <summary>
    /// Creates a pipeline selection for a frame producer.
    /// </summary>
    public static RenderPipelineAsset pipeline { get; } = new() { pipelineTypeId = ID };

    /// <summary>
    /// Collects and sorts draws for one immutable frame snapshot.
    /// </summary>
    public static RenderFrameData CreateFrame(
        ContentReadScope content,
        View2D view,
        Color background
    ) {
        var data = new RenderFrameData();
        data.Set(CHANNEL, new Frame(SortingResolver.Collect(content, view), background));
        return data;
    }

    /// <inheritdoc/>
    public override void Build(RenderPipelineContext context)
    {
        if (!context.outputTexture.isValid
            || !context.request.data.TryGet(CHANNEL, out Frame? frame)
            || frame is null
        ) {
            return;
        }
        RenderViewport viewport = context.request.viewport;
        Color color = frame.background;
        context.graph
            .AddRasterPass(
                "2D Scene",
                PHASE,
                (frame.items, viewport),
                static (
                    data,
                    pass
                ) =>
                {
                    RenderCommandEncoder commands = pass.commands;
                    RenderViewport area = data.viewport;
                    commands.SetViewport(area.x, area.y, area.width, area.height);
                    foreach (DrawItem2D item in data.items)
                    {
                        item.encode(commands);
                    }
                }
            )
            .UseColorAttachment(
                context.outputTexture,
                0,
                context.preservePresentationTarget ? RenderLoadAction.Load : RenderLoadAction.Clear,
                clearColor: new RenderClearColor(color.r, color.g, color.b, color.a)
            );
    }

    private sealed record Frame(
        DrawItem2D[] items,
        Color background
    );
}
