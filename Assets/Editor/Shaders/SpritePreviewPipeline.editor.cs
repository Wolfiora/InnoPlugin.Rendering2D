using System;
using System.Buffers.Binary;
using InnoEditor.Shaders;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Renders the isolated compiled candidate through the ordinary material binder and Render Graph.
/// </summary>
[RenderPipelineExtension(PIPELINE_ID)]
public sealed class SpritePreviewPipeline : RenderPipeline
{
    /// <summary>
    /// Identifies the Editor-only preview pipeline; runtime packages do not carry this implementation.
    /// </summary>
    public const string PIPELINE_ID = "inno.rendering.2d.sprite-preview";

    private static readonly RenderBindingID MATERIAL_BINDING = new("u_spriteMaterial");
    private static readonly RenderBindingID SPRITE_TEXTURE_BINDING = new("s_spriteTexture");
    private static readonly RenderBindingID NORMAL_TEXTURE_BINDING = new("s_normalTexture");
    private static readonly RenderBindingID EMISSION_TEXTURE_BINDING = new("s_emissionTexture");

    private static readonly RenderBindingID[] LIGHT_COLOR_BINDINGS =
    [
        new RenderBindingID("s_lightColor0"),
        new RenderBindingID("s_lightColor1"),
        new RenderBindingID("s_lightColor2"),
        new RenderBindingID("s_lightColor3")
    ];

    private static readonly RenderBindingID[] LIGHT_DIRECTION_BINDINGS =
    [
        new RenderBindingID("s_lightDirection0"),
        new RenderBindingID("s_lightDirection1"),
        new RenderBindingID("s_lightDirection2"),
        new RenderBindingID("s_lightDirection3")
    ];

    private readonly RenderVertexLayout m_vertices = new([
        new RenderVertexAttribute(RenderVertexSemantic.Position, RenderVertexFormat.Float2)
    ]);

    private readonly RenderVertexLayout m_instances = new([
        new RenderVertexAttribute(RenderVertexSemantic.TextureCoordinate3, RenderVertexFormat.Float4),
        new RenderVertexAttribute(RenderVertexSemantic.TextureCoordinate4, RenderVertexFormat.Float4),
        new RenderVertexAttribute(RenderVertexSemantic.TextureCoordinate5, RenderVertexFormat.Float4),
        new RenderVertexAttribute(RenderVertexSemantic.TextureCoordinate6, RenderVertexFormat.Float4),
        new RenderVertexAttribute(RenderVertexSemantic.TextureCoordinate7, RenderVertexFormat.Float4)
    ], 80);

    private readonly byte[] m_vertexBytes = Floats([0, 0, 1, 0, 1, 1, 0, 1]);
    private readonly byte[] m_instanceBytes = Floats([-0.8f, -0.8f, 0.8f, -0.8f, -0.8f, 0.8f, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1, 1, 1, 1]);
    private readonly byte[] m_indices = [0, 0, 1, 0, 2, 0, 0, 0, 2, 0, 3, 0];
    private readonly byte[] m_material = Floats([1, 1, 1, 0]);
    private readonly float[] m_identity = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];

    /// <summary>
    /// Gets the frame-only domain preview input channel.
    /// </summary>
    public static RenderDataChannelID channel => new(PIPELINE_ID);

    /// <inheritdoc/>
    public override void Build(RenderPipelineContext context)
    {
        if (!context.outputTexture.isValid)
        {
            throw new InvalidOperationException("A preview requires an offscreen output.");
        }
        if (!context.request.data.TryGet(channel, out ShaderPreviewContext? preview) || preview is null)
        {
            throw new InvalidOperationException("Sprite preview input is missing.");
        }
        if (!context.resourceService.TryResolveMaterialArtifact(
            preview.resourceID,
            preview.artifact,
            preview.material,
            Rendering2DIds.spriteContract,
            Rendering2DIds.alphaRole,
            ShaderProgramKind.Raster,
            m_vertices,
            null,
            preview.diagnostics,
            out RenderMaterialPass? material
        ) || material is null
        ) {
            return;
        }

        IRenderResourceService resources = context.resourceService;
        PersistentBufferHandle vertices = resources.AcquireBuffer(
            new RenderPersistentResourceID(PIPELINE_ID + "/vertices"),
            1,
            new PersistentBufferDescriptor(new RenderBufferDescriptor(4, 8, RenderBufferUsage.Vertex), m_vertices),
            m_vertexBytes,
            "Preview quad vertices"
        );
        PersistentBufferHandle indices = resources.AcquireBuffer(
            new RenderPersistentResourceID(PIPELINE_ID + "/indices"),
            1,
            new PersistentBufferDescriptor(
                new RenderBufferDescriptor(6, 2, RenderBufferUsage.Index),
                indexFormat: RenderIndexFormat.UInt16
            ),
            m_indices,
            "Preview quad indices"
        );
        PersistentBufferHandle instances = resources.AcquireBuffer(
            new RenderPersistentResourceID(PIPELINE_ID + "/instances"),
            1,
            new PersistentBufferDescriptor(new RenderBufferDescriptor(1, 80, RenderBufferUsage.Vertex), m_instances),
            m_instanceBytes,
            "Preview Sprite instance"
        );
        PersistentTextureHandle white = Texture("white", [255, 255, 255, 255]);
        PersistentTextureHandle black = Texture("black", [0, 0, 0, 255]);
        PersistentTextureHandle normal = Texture("normal", [128, 128, 255, 255]);
        var data = new DrawData(material, vertices, indices, instances, white, black, normal, m_material, context.request.viewport);
        RasterPassBuilder pass = context.graph.AddRasterPass("Sprite draft preview", new RenderPhaseID(PIPELINE_ID), data, static (
            value,
            render
        ) => Draw(value, render.commands));
        pass.SetViewTransform(m_identity, m_identity);
        pass.UseColorAttachment(
            context.outputTexture,
            0,
            RenderLoadAction.Clear,
            RenderStoreAction.Store,
            new RenderClearColor(0.055f, 0.055f, 0.065f, 1)
        );
        context.graph.MarkOutput(context.outputTexture);
        PersistentTextureHandle Texture(
            string name,
            byte[] rgba
        ) => resources.AcquireTexture(
            new RenderPersistentResourceID(PIPELINE_ID + "/" + name),
            1,
            new RenderTextureDescriptor(1, 1, RenderTextureFormat.RGBA8, RenderTextureUsage.Sampled),
            [new RenderTextureSubresourceData(0, 0, rgba)],
            "Preview " + name
        );
    }

    private static void Draw(
        DrawData data,
        RenderCommandEncoder commands
    ) {
        commands.SetViewport(0, 0, data.viewport.width, data.viewport.height);
        data.material.Bind(commands);
        SetUniform(data.material, commands, MATERIAL_BINDING, data.parameters);
        BindTexture(data.material, commands, SPRITE_TEXTURE_BINDING, data.white);
        BindTexture(data.material, commands, NORMAL_TEXTURE_BINDING, data.normal);
        BindTexture(data.material, commands, EMISSION_TEXTURE_BINDING, data.black);
        for (int index = 0; index < 4; index++)
        {
            BindTexture(data.material, commands, LIGHT_COLOR_BINDINGS[index], data.white);
            BindTexture(data.material, commands, LIGHT_DIRECTION_BINDINGS[index], data.black);
        }
        commands.BindVertexBuffer(data.vertices);
        commands.BindIndexBuffer(data.indices);
        commands.BindInstanceBuffer(data.instances, 0, 1);
        commands.DrawIndexed(6);
    }

    private static void SetUniform(
        RenderMaterialPass material,
        RenderCommandEncoder commands,
        RenderBindingID binding,
        ReadOnlySpan<byte> value
    ) {
        if (material.UsesBinding(binding, RenderShaderBindingKind.Uniform))
        {
            commands.SetUniform(binding, value);
        }
    }

    private static void BindTexture(
        RenderMaterialPass material,
        RenderCommandEncoder commands,
        RenderBindingID binding,
        PersistentTextureHandle texture
    ) {
        if (material.UsesBinding(binding, RenderShaderBindingKind.Texture))
        {
            commands.BindTexture(binding, texture, new RenderSamplerState());
        }
    }

    private static byte[] Floats(float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 4, 4), values[index]);
        }
        return bytes;
    }

    private sealed record DrawData(
        RenderMaterialPass material,
        PersistentBufferHandle vertices,
        PersistentBufferHandle indices,
        PersistentBufferHandle instances,
        PersistentTextureHandle white,
        PersistentTextureHandle black,
        PersistentTextureHandle normal,
        byte[] parameters,
        RenderViewport viewport
    );
}
