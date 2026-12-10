using System;
using System.Buffers.Binary;
using Inno.Plugin.Rendering2D.Core;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Lighting;

internal sealed record LightDraw2D(
    LightType2D type,
    Vector3 center,
    Vector2 axis,
    Color color,
    float intensity,
    float radius,
    float angle,
    float falloff,
    Vector3[] polygon,
    Vector3[] visiblePolygon,
    RenderTextureArtifactReference? cookie
) {
    private const int STRIDE = 80;
    private static readonly ShaderContractID CONTRACT = new("inno.rendering.2d.light");
    private static readonly ShaderPassRoleID ROLE = new("inno.rendering.2d.additive");
    private static readonly RenderBindingID COOKIE = new("s_cookie");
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
    private static readonly RenderPersistentResourceID QUAD_ID = new("inno.rendering2d.lighting.quad");
    private static readonly RenderPersistentResourceID WHITE_ID = new("inno.rendering2d.lighting.white");
    private static readonly PersistentBufferDescriptor QUAD_DESCRIPTOR = new(new RenderBufferDescriptor(6, 8, RenderBufferUsage.Vertex), QUAD_LAYOUT);
    private static readonly RenderTextureDescriptor WHITE_DESCRIPTOR = new(1, 1, RenderTextureFormat.RGBA8, RenderTextureUsage.Sampled);
    private static readonly RenderTextureSubresourceData[] WHITE = [new(0, 0, [255, 255, 255, 255])];
    private static readonly byte[] QUAD = Pack([0, 0, 1, 0, 1, 1, 0, 0, 1, 1, 0, 1]);

    internal Action<RenderCommandEncoder>? Prepare(RenderPipelineContext context)
    {
        if (!Assets.TryLoad(Assets.LocalPath("Shaders/Pipeline/Lighting/LightAccumulation.ishader"), out ShaderAsset? shader)
            || shader is not { isMissing: false })
        {
            return null;
        }
        var resources = context.resourceService;
        var material = new MaterialAsset { shader = shader };
        resources.PrewarmMaterial(material);
        PersistentTextureHandle texture;
        if (cookie is { } artifact)
        {
            resources.PrewarmTextureArtifact(artifact);
            if (!resources.TryResolveTextureArtifact(artifact, out texture))
            {
                return null;
            }
        }
        else
        {
            texture = resources.AcquireTexture(WHITE_ID, 1, WHITE_DESCRIPTOR, WHITE, "2D light white cookie");
        }
        if (!resources.TryResolveGraphicsMaterial(material, CONTRACT, ROLE, QUAD_LAYOUT, null, out RenderMaterialPass? pass)
            || pass is null)
        {
            return null;
        }
        byte[] instances = Geometry();
        if (instances.Length == 0)
        {
            return null;
        }
        var vertices = resources.AcquireBuffer(QUAD_ID, 1, QUAD_DESCRIPTOR, QUAD, "2D light quad");
        var upload = context.uploads.UploadBuffer(INSTANCE_UPLOAD, instances, "2D light geometry");
        return commands =>
        {
            pass.Bind(commands);
            commands.BindTexture(COOKIE, texture);
            commands.BindVertexBuffer(vertices);
            commands.BindInstanceBuffer(upload);
            commands.Draw(6, upload.elementCount);
        };
    }

    private byte[] Geometry()
    {
        if (type == LightType2D.Freeform)
        {
            int[] triangles = LightPolygon2D.Triangulate(polygon);
            byte[] result = new byte[triangles.Length / 3 * STRIDE];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = polygon[triangles[i]];
                Vector3 b = polygon[triangles[i + 1]];
                Vector3 c = polygon[triangles[i + 2]];
                Write(result.AsSpan(i / 3 * STRIDE, STRIDE), a, b, a, c);
            }
            return result;
        }

        if (visiblePolygon.Length >= 3)
        {
            byte[] result = new byte[(visiblePolygon.Length - 1) * STRIDE];
            for (int i = 0; i < visiblePolygon.Length - 1; i++)
            {
                Write(
                    result.AsSpan(i * STRIDE, STRIDE),
                    center,
                    visiblePolygon[i],
                    center,
                    visiblePolygon[i + 1]
                );
            }
            return result;
        }

        byte[] quad = new byte[STRIDE];
        if (type == LightType2D.Global)
        {
            Write(quad, new(-1, -1, 0), new(1, -1, 0), new(-1, 1, 0), new(1, 1, 0));
        }
        else
        {
            Write(quad,
                new(center.x - radius, center.y - radius, center.z),
                new(center.x + radius, center.y - radius, center.z),
                new(center.x - radius, center.y + radius, center.z),
                new(center.x + radius, center.y + radius, center.z));
        }
        return quad;
    }

    private void Write(
        Span<byte> destination,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d
    ) {
        WriteFloats(destination,
        [
            a.x, a.y, b.x, b.y,
            c.x, c.y, d.x, d.y,
            center.x, center.y, axis.x, axis.y,
            center.z, (float)type, radius, falloff,
            color.r * intensity, color.g * intensity, color.b * intensity,
            angle >= 360 ? -2 : MathF.Cos(angle * MathF.PI / 360)
        ]);
    }

    private static byte[] Pack(ReadOnlySpan<float> values)
    {
        byte[] destination = new byte[values.Length * sizeof(float)];
        WriteFloats(destination, values);
        return destination;
    }

    private static void WriteFloats(
        Span<byte> destination,
        ReadOnlySpan<float> values
    ) {
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(destination[(i * sizeof(float))..], values[i]);
        }
    }
}
