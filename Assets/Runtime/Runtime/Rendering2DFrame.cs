using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Core;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;
using InnoEngine.Scene;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D;

internal sealed record Rendering2DFrame
{
    internal required RenderView view { get; init; }
    internal required int cameraPriority { get; init; }
    internal required int pixelWidth { get; init; }
    internal required int pixelHeight { get; init; }
    internal required float[] viewMatrix { get; init; }
    internal required float[] projectionMatrix { get; init; }
    internal required Rect worldBounds { get; init; }
    internal required Vector2 viewCenter { get; init; }
    internal required float viewHalfWidth { get; init; }
    internal required float viewHalfHeight { get; init; }
    internal required Quaternion viewRotation { get; init; }
    internal required RenderClearColor clearColor { get; init; }
    internal required bool clearTarget { get; init; }
    internal required MaterialAsset? defaultMaterial { get; init; }
    internal required Rendering2DPostProcessSettings? postProcess { get; init; }
    internal required Rendering2DLight[] lights { get; init; }
    internal required Rendering2DShadowCaster[] shadowCasters { get; init; }
    internal required Rendering2DDrawBatch[] batches { get; init; }
    internal required Rendering2DSceneDraw[] sceneDraws { get; init; }
    internal required Rendering2DDrawBatch[] maskBatches { get; init; }
    internal required bool masksUnavailable { get; init; }
    internal required Rendering2DPickRecord[] pickRecords { get; init; }
    internal required string[] diagnostics { get; init; }

    internal (Vector2 topLeft, Vector2 horizontal, Vector2 vertical) pickSpace
    {
        get
        {
            Vector2 horizontal = Vector2.Transform(new Vector2(2f * viewHalfWidth, 0f), viewRotation);
            Vector2 vertical = Vector2.Transform(new Vector2(0f, -2f * viewHalfHeight), viewRotation);
            return (viewCenter - (horizontal + vertical) * 0.5f, horizontal, vertical);
        }
    }

    internal GameObject? Pick(
        float normalizedX,
        float normalizedY
    ) {
        (Vector2 topLeft, Vector2 horizontal, Vector2 vertical) = pickSpace;
        Vector2 world = topLeft + horizontal * normalizedX + vertical * normalizedY;
        for (int index = pickRecords.Length - 1; index >= 0; index--)
        {
            Rendering2DPickRecord record = pickRecords[index];
            if (record.bounds.Contains(world))
            {
                return record.gameObject;
            }
        }
        return null;
    }
}

internal sealed class Rendering2DGeometryCache
{
    internal Rendering2DFrameFingerprint fingerprint;
    internal Rendering2DSortKey[] layout = [];
    internal Rendering2DFrame? frame;
}

internal sealed record Rendering2DFrameSequence(Rendering2DFrame[] frames);

internal readonly record struct Rendering2DCameraSnapshot(
    string id,
    Vector3 position,
    Quaternion rotation,
    float orthographicSize,
    GameLayerMask cullingMask,
    bool pixelPerfect,
    bool clearTarget,
    Color clearColor,
    PostProcessProfile2DAsset? postProcess,
    int priority
) {
    internal static Rendering2DCameraSnapshot Capture(Camera2D camera)
        => new(
            $"2D/{camera.identity.persistentID:D}",
            camera.transform.worldPosition,
            camera.transform.worldRotation,
            camera.orthographicSize,
            camera.cullingMask,
            camera.pixelPerfect,
            camera.clearTarget,
            camera.clearColor,
            camera.postProcess,
            camera.priority
        );
}

internal readonly record struct Rendering2DPostProcessSettings(
    float exposure,
    float contrast,
    float saturation,
    bool toneMapping,
    float bloomIntensity,
    float bloomThreshold,
    int bloomLevels,
    float bloomScatter,
    float vignette,
    int pixelation
);

internal sealed record Rendering2DDrawBatch(
    MaterialAsset material,
    Rendering2DTextureSource texture,
    Rendering2DTextureSource normalMap,
    Rendering2DTextureSource emissionMap,
    SpriteBlendMode2D blendMode,
    SpriteSamplingMode2D sampling,
    byte[] instanceBytes,
    int instanceCount,
    RenderPersistentResourceID? persistentInstanceBuffer,
    long instanceRevision,
    ulong maskSet,
    SpriteMaskInteraction2D maskInteraction,
    Color emissionColor,
    int lightingLayer,
    byte lightBlendStyles
);

internal readonly record struct Rendering2DSceneDraw(
    Rendering2DDrawBatch? batch,
    ViewContentItem? content,
    IReadOnlyList<Rendering2DQuad>? pointerOccluders = null,
    int contentIndex = -1
);

internal sealed record Rendering2DPickRecord(
    GameObject gameObject,
    Rect bounds,
    Rendering2DSortKey sortKey
);

internal readonly record struct Rendering2DSortKey(
    int domain,
    int layer,
    int order,
    float depth,
    int sequence,
    Guid groupID = default,
    int childLayer = 0,
    int childOrder = 0
) : IComparable<Rendering2DSortKey>
{
    public int CompareTo(Rendering2DSortKey other)
    {
        int result = domain.CompareTo(other.domain);
        if (result != 0)
        {
            return result;
        }
        result = layer.CompareTo(other.layer);
        if (result != 0)
        {
            return result;
        }
        result = order.CompareTo(other.order);
        if (result != 0)
        {
            return result;
        }
        result = groupID.CompareTo(other.groupID);
        if (result != 0)
        {
            return result;
        }
        result = childLayer.CompareTo(other.childLayer);
        if (result != 0)
        {
            return result;
        }
        result = childOrder.CompareTo(other.childOrder);
        if (result != 0)
        {
            return result;
        }
        result = depth.CompareTo(other.depth);
        return result != 0 ? result : sequence.CompareTo(other.sequence);
    }
}

internal readonly record struct Rendering2DVertex(
    float x,
    float y,
    float z,
    float u,
    float v,
    uint color,
    float shape
);

internal sealed record Rendering2DQuad(
    MaterialAsset material,
    Rendering2DTextureSource texture,
    SpriteBlendMode2D blendMode,
    SpriteSamplingMode2D sampling,
    Rendering2DSortKey sortKey,
    GameObject? owner,
    Rendering2DVertex bottomLeft,
    Rendering2DVertex bottomRight,
    Rendering2DVertex topRight,
    Rendering2DVertex topLeft
) {
    internal string? persistentGroupID { get; init; }
    internal float alphaCutoff { get; init; } = 0.001f;
    internal ulong maskSet { get; init; }
    internal SpriteMaskInteraction2D maskInteraction { get; init; }
    internal Rendering2DTextureSource normalMap { get; init; }
    internal Rendering2DTextureSource emissionMap { get; init; }
    internal Color emissionColor { get; init; } = Color.BLACK;
    internal byte lightBlendStyles { get; init; }
    internal int lightingLayer { get; init; }

    internal Rect GetBounds()
    {
        float minimumX = MathF.Min(MathF.Min(bottomLeft.x, bottomRight.x), MathF.Min(topRight.x, topLeft.x));
        float minimumY = MathF.Min(MathF.Min(bottomLeft.y, bottomRight.y), MathF.Min(topRight.y, topLeft.y));
        float maximumX = MathF.Max(MathF.Max(bottomLeft.x, bottomRight.x), MathF.Max(topRight.x, topLeft.x));
        float maximumY = MathF.Max(MathF.Max(bottomLeft.y, bottomRight.y), MathF.Max(topRight.y, topLeft.y));
        return new Rect(minimumX, minimumY, maximumX - minimumX, maximumY - minimumY);
    }
}

internal readonly record struct Rendering2DTextureSource(
    TextureAsset? directTexture,
    RenderTextureArtifactReference? artifact
) {
    internal static Rendering2DTextureSource none => default;

    internal static Rendering2DTextureSource FromTexture(TextureAsset texture) => new(texture, null);

    internal static Rendering2DTextureSource FromArtifact(RenderTextureArtifactReference artifact) => new(null, artifact);
}

internal readonly record struct Rendering2DLight(
    LightKind2D kind,
    Vector2 position,
    Vector2 direction,
    Color color,
    float intensity,
    float range,
    float spotAngle,
    float falloff,
    LightBlendStyle2D blendStyle,
    Rendering2DTextureSource cookie,
    Vector2[] shape,
    bool castShadows,
    float shadowSoftness,
    float normalIntensity,
    GameLayerMask layers
);

internal readonly record struct Rendering2DShadowCaster(
    Vector2[] shape,
    byte lightBlendStyles,
    bool selfShadows,
    GameLayer layer
);

internal readonly record struct Rendering2DFrameFingerprint(
    ulong first,
    ulong second
);
