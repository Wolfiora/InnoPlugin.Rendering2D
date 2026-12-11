using System;
using System.Collections.Generic;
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
    ) => CreateFrame(content, view, background, null, []);

    /// <summary>
    /// Collects 2D draws and model-independent world content for a host output.
    /// </summary>
    public static RenderFrameData CreateFrame(
        RenderOutputSession session,
        View2D view,
        Color background,
        bool routeInput = true
    ) {
        var renderView = new RenderView(session.id, session.viewport, view.view, view.projection);
        var contentContext = new ViewContentContext(
            session.content,
            session.id,
            renderView,
            session.frameIndex,
            session.deltaTime,
            session.input
        );
        return CreateFrame(
            session.content, view, background, contentContext, session.viewContent.Collect(contentContext), routeInput
        );
    }

    private static RenderFrameData CreateFrame(
        ContentReadScope content,
        View2D view,
        Color background,
        ViewContentContext? contentContext,
        IReadOnlyList<ViewContentItem> externalItems,
        bool routeInput = false
    ) {
        var surfacePasses = new List<SurfacePass2D>();
        DrawItem2D[] items = SortingResolver.Collect(content, view, surfacePasses, externalItems, contentContext?.view);
        if (routeInput && contentContext is not null)
        {
            ViewContentInput2D.Route(contentContext, items);
        }
        var data = new RenderFrameData();
        data.Set(CHANNEL, new Frame(items, surfacePasses.ToArray(), view, background));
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
        var draws = new List<Action<RenderCommandEncoder>>(frame.items.Length);
        var reads = new HashSet<RenderTextureHandle>();
        var emptySurface = new Dictionary<RenderBindingID, RenderTextureHandle>();
        var surfaces = new Dictionary<(Guid layer, RenderBindingID binding), RenderTextureHandle>();
        var prepared = new Dictionary<int, Action<RenderCommandEncoder>?>();
        var view = new float[16];
        var projection = new float[16];
        frame.view.view.CopyToColumnMajor(view);
        frame.view.projection.CopyToColumnMajor(projection);
        bool clear = !context.preservePresentationTarget;
        RenderTextureHandle stencil = default;
        foreach (DrawItem2D item in frame.items)
        {
            var inputs = ResolveInputs(item);
            if ((item.prepare is null ? item.encode : item.prepare(context, inputs)) is { } draw)
            {
                if (!item.requiresStencil)
                {
                    draws.Add(draw);
                    reads.UnionWith(inputs.Values);
                    continue;
                }
                if (draws.Count > 0)
                {
                    AddPass(draws.ToArray(), default);
                    draws.Clear();
                    reads.Clear();
                }
                if (!stencil.isValid)
                {
                    RenderTextureDescriptor? output = context.request.target.texture?.descriptor;
                    stencil = context.graph.CreateTexture(
                        "2D Scene Stencil",
                        new RenderTextureDescriptor(
                            output?.width ?? viewport.x + viewport.width,
                            output?.height ?? viewport.y + viewport.height,
                            RenderTextureFormat.Depth24Stencil8,
                            RenderTextureUsage.DepthStencilAttachment,
                            sampleCount: output?.sampleCount ?? 1
                        )
                    );
                }
                reads.UnionWith(inputs.Values);
                AddPass([draw], stencil);
                reads.Clear();
            }
        }
        if (clear || draws.Count > 0)
        {
            AddPass(draws.ToArray(), default);
        }

        Dictionary<RenderBindingID, RenderTextureHandle> ResolveInputs(DrawItem2D item)
        {
            if (item.prepare is null || item.surfaceInputs is not { Count: > 0 } bindings || frame.surfacePasses.Length == 0)
            {
                return emptySurface;
            }
            var result = new Dictionary<RenderBindingID, RenderTextureHandle>();
            foreach (RenderBindingID binding in bindings)
            {
                var key = (item.layer, binding);
                if (!surfaces.TryGetValue(key, out RenderTextureHandle texture))
                {
                    texture = BuildSurface(item.layer, binding);
                    surfaces.Add(key, texture);
                }
                if (texture.isValid)
                {
                    result.TryAdd(binding, texture);
                }
            }
            return result;
        }

        RenderTextureHandle BuildSurface(
            Guid layer,
            RenderBindingID binding
        ) {
            if (!context.capabilities.SupportsRenderTarget(RenderTextureFormat.RGBA16Float))
            {
                return default;
            }

            var pending = new List<Action<RenderCommandEncoder>>();
            for (int i = 0; i < frame.surfacePasses.Length; i++)
            {
                SurfacePass2D contribution = frame.surfacePasses[i];
                if (contribution.binding != binding || !contribution.Targets(layer))
                {
                    continue;
                }
                if (!prepared.TryGetValue(i, out Action<RenderCommandEncoder>? draw))
                {
                    draw = contribution.prepare(context);
                    prepared.Add(i, draw);
                }
                if (draw is not null)
                {
                    pending.Add(draw);
                }
            }
            if (pending.Count == 0)
            {
                return default;
            }
            RenderTextureHandle texture = context.graph.CreateTexture(
                $"2D Surface {binding} ({layer})",
                new RenderTextureDescriptor(
                    viewport.width,
                    viewport.height,
                    RenderTextureFormat.RGBA16Float,
                    RenderTextureUsage.ColorAttachment | RenderTextureUsage.Sampled
                )
            );
            context.graph.AddRasterPass(
                "2D Surface",
                PHASE,
                (draws: pending.ToArray(), viewport.width, viewport.height),
                static (
                    data,
                    pass
                ) =>
                {
                    pass.commands.SetViewport(0, 0, data.width, data.height);
                    foreach (Action<RenderCommandEncoder> draw in data.draws)
                    {
                        draw(pass.commands);
                    }
                }
            ).SetViewTransform(view, projection).UseColorAttachment(texture, 0, RenderLoadAction.Clear);
            return texture;
        }

        void AddPass(
            Action<RenderCommandEncoder>[] pending,
            RenderTextureHandle depth
        ) {
            RasterPassBuilder pass = context.graph
            .AddRasterPass(
                "2D Scene",
                PHASE,
                (draws: pending, viewport),
                static (
                    data,
                    pass
                ) =>
                {
                    RenderCommandEncoder commands = pass.commands;
                    RenderViewport area = data.viewport;
                    commands.SetViewport(area.x, area.y, area.width, area.height);
                    foreach (Action<RenderCommandEncoder> draw in data.draws)
                    {
                        draw(commands);
                    }
                }
            )
            .SetViewTransform(view, projection)
            .UseColorAttachment(
                context.outputTexture,
                0,
                clear ? RenderLoadAction.Clear : RenderLoadAction.Load,
                clearColor: new RenderClearColor(color.r, color.g, color.b, color.a)
            );
            if (depth.isValid)
            {
                pass.UseDepthAttachment(depth, RenderLoadAction.Clear, RenderStoreAction.Discard, clearStencil: 0);
            }
            foreach (RenderTextureHandle input in reads)
            {
                pass.ReadTexture(input);
            }
            clear = false;
        }
    }

    private sealed record Frame(
        DrawItem2D[] items,
        SurfacePass2D[] surfacePasses,
        View2D view,
        Color background
    );
}
