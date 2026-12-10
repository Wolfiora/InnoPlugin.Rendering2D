using System;
using System.Buffers.Binary;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;
using Inno.Plugin.Rendering2D.Core;

namespace Inno.Plugin.Rendering2D.Sprites;

internal readonly record struct SpriteDraw(
    Vector3 origin,
    Vector3 right,
    Vector3 top,
    Vector4 uv,
    Color tint,
    RenderTextureArtifactReference texture,
    MaterialAsset? material,
    float cutoff = 0
) {
    private const int STRIDE = 80;
    private static readonly ShaderContractID CONTRACT = new("inno.rendering.2d.sprite");
    private static readonly ShaderPassRoleID ROLE = new("inno.rendering.2d.alpha");
    private static readonly RenderBindingID COLOR_TEXTURE = new("s_spriteTexture");
    private static readonly RenderVertexLayout QUAD_LAYOUT = new([new(RenderVertexSemantic.Position, RenderVertexFormat.Float2)]);
    private static readonly RenderVertexLayout INSTANCE_LAYOUT = new(
        [
            new(RenderVertexSemantic.TextureCoordinate3, RenderVertexFormat.Float4),
            new(RenderVertexSemantic.TextureCoordinate4, RenderVertexFormat.Float4),
            new(RenderVertexSemantic.TextureCoordinate5, RenderVertexFormat.Float4),
            new(RenderVertexSemantic.TextureCoordinate6, RenderVertexFormat.Float4),
            new(RenderVertexSemantic.TextureCoordinate7, RenderVertexFormat.Float4)
        ],
        STRIDE
    );
    private static readonly RenderBufferUploadDescriptor INSTANCE_UPLOAD = new(STRIDE, RenderBufferUsage.Vertex, INSTANCE_LAYOUT);
    private static readonly RenderPersistentResourceID QUAD_ID = new("inno.rendering2d.sprites.quad.vertices");
    private static readonly RenderPersistentResourceID BLACK_TEXTURE_ID = new("inno.rendering2d.sprites.black-surface");
    private static readonly PersistentBufferDescriptor QUAD_DESCRIPTOR = new(new RenderBufferDescriptor(6, 8, RenderBufferUsage.Vertex), QUAD_LAYOUT);
    private static readonly RenderTextureDescriptor BLACK_TEXTURE_DESCRIPTOR = new(
        1,
        1,
        RenderTextureFormat.RGBA8,
        RenderTextureUsage.Sampled
    );
    private static readonly RenderTextureSubresourceData[] BLACK_TEXTURE_DATA = [new(0, 0, [0, 0, 0, 255])];
    private static readonly byte[] QUAD = Pack([0, 0, 1, 0, 1, 1, 0, 0, 1, 1, 0, 1]);

    internal Action<RenderCommandEncoder>? Prepare(
        RenderPipelineContext context,
        RenderStencilState? stencil = null,
        RenderRasterState? raster = null,
        RenderTextureHandle[]? illumination = null
    ) {
        MaterialAsset? selected = material;
        if (selected is null && Assets.TryLoad(Assets.LocalPath("Shaders/Sprite/DefaultSprite.ishader"), out ShaderAsset? shader)
            && shader is { isMissing: false })
        {
            selected = new MaterialAsset { shader = shader };
        }
        if (selected is null || selected.isMissing)
        {
            return null;
        }
        var resources = context.resourceService;
        bool useDefaultMaterial = material is null;
        bool isLit = useDefaultMaterial && illumination is not null
            && Array.Exists(illumination, static value => value.isValid);
        resources.PrewarmMaterial(selected);
        resources.PrewarmTextureArtifact(texture);
        if (!resources.TryResolveGraphicsMaterial(selected, CONTRACT, ROLE, QUAD_LAYOUT, null, out RenderMaterialPass? pass)
            || pass is null || !resources.TryResolveTextureArtifact(texture, out PersistentTextureHandle sampled))
        {
            return null;
        }

        PersistentBufferHandle quad = resources.AcquireBuffer(QUAD_ID, 1, QUAD_DESCRIPTOR, QUAD, "Sprite quad");
        PersistentTextureHandle blackSurface = useDefaultMaterial
            ? resources.AcquireTexture(
                BLACK_TEXTURE_ID,
                1,
                BLACK_TEXTURE_DESCRIPTOR,
                BLACK_TEXTURE_DATA,
                "Sprite unlit surface input"
            )
            : default;
        RenderBufferSlice instance = context.uploads.UploadBuffer(INSTANCE_UPLOAD, Pack(
        [
            origin.x, origin.y, right.x, right.y,
            top.x, top.y, uv.x, uv.y,
            uv.z, uv.y, uv.x, uv.w,
            origin.z, 0, cutoff, isLit ? 1 : 0,
            tint.r, tint.g, tint.b, tint.a
        ]), "Sprite instance");
        return commands =>
        {
            pass.Bind(commands);
            if (stencil is not null)
            {
                commands.SetStencil(stencil);
            }
            if (raster is not null)
            {
                commands.SetRasterState(raster);
            }
            commands.BindTexture(COLOR_TEXTURE, sampled);
            if (useDefaultMaterial)
            {
                for (int channel = 0; channel < 4; channel++)
                {
                    RenderTextureHandle surface = illumination is { Length: > 0 } && channel < illumination.Length
                        ? illumination[channel]
                        : default(RenderTextureHandle);
                    if (surface.isValid)
                    {
                        commands.BindTexture(SurfacePass2D.ColorChannel(channel), surface);
                    }
                    else
                    {
                        commands.BindTexture(SurfacePass2D.ColorChannel(channel), blackSurface);
                    }
                }
            }
            commands.BindVertexBuffer(quad);
            commands.BindInstanceBuffer(instance);
            commands.Draw(6);
            if (stencil is not null)
            {
                commands.SetStencil(RenderStencilState.disabled);
            }
        };
    }

    private static byte[] Pack(ReadOnlySpan<float> values)
    {
        byte[] bytes = new byte[values.Length * sizeof(float)];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * sizeof(float)), values[i]);
        }
        return bytes;
    }
}
