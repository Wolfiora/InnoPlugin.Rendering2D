using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents 2D behavior snapshots while the editor owns component identity, validation and history.
/// </summary>
[ElementEditor(typeof(SpriteRenderer2D))]
[ElementEditor(typeof(SpriteAnimator2D))]
[ElementEditor(typeof(TilemapRenderer2D))]
[ElementEditor(typeof(SortingGroup2D))]
[ElementEditor(typeof(Camera2D))]
[ElementEditor(typeof(Light2D))]
[ElementEditor(typeof(SpriteMask2D))]
[ElementEditor(typeof(ShadowCaster2D))]
[ElementEditor(typeof(ParticleSystem2D))]
public sealed class Rendering2DComponentInspectionDrawer : IElementEditor
{
    private readonly Dictionary<Guid, Dictionary<string, string>> m_views = [];

    /// <inheritdoc/>
    public AssetEditorPage Edit(
        AssetEditorFrame frame,
        object element
    ) {
        if (!m_views.TryGetValue(frame.assetID, out Dictionary<string, string>? choices))
        {
            if (m_views.Count >= 128)
            {
                m_views.Remove(m_views.Keys.First());
            }
            choices = new Dictionary<string, string>(StringComparer.Ordinal);
            m_views.Add(frame.assetID, choices);
        }
        var form = new Rendering2DForm(frame)
        {
            choices = choices,
            changed = !frame.readOnly && SceneTools2D.MoveVertex(frame.input, element)
        };
        switch (element)
        {
            case SpriteRenderer2D sprite:
                DrawSprite(form, sprite);
                break;
            case SpriteAnimator2D animator:
                DrawAnimator(form, animator);
                if (!frame.HasComponent<SpriteRenderer2D>())
                {
                    form.Hint("Add a Sprite Renderer to this object to display its animation.");
                }
                break;
            case TilemapRenderer2D map:
                DrawTilemap(form, map);
                break;
            case SortingGroup2D group:
                form.Sorting(group.sortingLayer, value => group.sortingLayer = value);
                form.Property("Order In Layer", group.orderInLayer, value => group.orderInLayer = value);
                break;
            case SpriteMask2D mask:
                DrawMask(form, mask);
                break;
            case ParticleSystem2D particles:
                form.Reference("Effect", particles.effect, value => particles.effect = value, "Edit Particle Effect");
                form.Property("Play On Start", particles.playOnStart, value => particles.playOnStart = value);
                form.Unsigned("Seed", particles.seed, value => particles.seed = value);
                form.Sorting(particles.sortingLayer, value => particles.sortingLayer = value);
                form.Property("Order In Layer", particles.orderInLayer, value => particles.orderInLayer = value);
                break;
            case Camera2D camera:
                DrawCamera(form, camera);
                break;
            case Light2D light:
                DrawLight(form, light);
                break;
            case ShadowCaster2D caster:
                form.Heading("Occluder");
                form.Points(caster.shape, value => caster.shape = value);
                form.Property("Self Shadows", caster.selfShadows, value => caster.selfShadows = value);
                form.Styles(caster.lightBlendStyles, value => caster.lightBlendStyles = value);
                break;
            default:
                throw new ArgumentException("The component has no 2D inspector.", nameof(element));
        }
        byte[]? replacement = form.changed && !frame.readOnly ? frame.EncodeElement(element) : null;
        return new AssetEditorPage(form.items.ToArray(), replacement, gesture: form.gesture, selection: form.selection);
    }

    private static void DrawSprite(
        Rendering2DForm form,
        SpriteRenderer2D sprite
    ) {
        SpriteReference2D source = sprite.sprite;
        if (form.Sprite("Sprite", ref source))
        {
            sprite.sprite = source;
            form.changed = true;
        }

        form.Property("Primitive", sprite.primitive, value => sprite.primitive = value);
        form.Property("Draw Mode", sprite.drawMode, value => sprite.drawMode = value);
        form.Property("Size", sprite.size, value => sprite.size = value);
        form.Property("Pivot", sprite.pivot, value => sprite.pivot = value);
        form.Property("Pixels Per Unit", sprite.pixelsPerUnit, value => sprite.pixelsPerUnit = value, 0);
        form.Property("Flip X", sprite.flipX, value => sprite.flipX = value);
        form.Property("Flip Y", sprite.flipY, value => sprite.flipY = value);
        form.Property("Sampling", sprite.sampling, value => sprite.sampling = value);
        form.Reference("Material", sprite.material, value => sprite.material = value);
        form.Property("Color", sprite.color, value => sprite.color = value);
        form.Property("Blend Mode", sprite.blendMode, value => sprite.blendMode = value);
        if (sprite.material is null || sprite.material.isMissing)
        {
            form.Hint("Assign a Sprite Material to render this object.");
        }
        form.Sorting(sprite.sortingLayer, value => sprite.sortingLayer = value);
        form.Property("Order In Layer", sprite.orderInLayer, value => sprite.orderInLayer = value);
        form.Property("Mask Interaction", sprite.maskInteraction, value => sprite.maskInteraction = value);
        form.Property("Receive Lighting", sprite.receiveLighting, value => sprite.receiveLighting = value);
        if (sprite.receiveLighting)
        {
            form.Reference("Normal Map", sprite.normalMap, value => sprite.normalMap = value);
            form.Reference("Emission Map", sprite.emissionMap, value => sprite.emissionMap = value);
            form.Property("Emission Color", sprite.emissionColor, value => sprite.emissionColor = value);
            form.Styles(sprite.lightBlendStyles, value => sprite.lightBlendStyles = value);
        }
        if (form.Advanced())
        {
            form.Hint("Culling padding and pointer occlusion do not change the artwork.");
            form.Property("Bounds Padding", sprite.boundsPadding, value => sprite.boundsPadding = value, 0);
            form.Property("Pointer Pass Through", sprite.pointerPassThrough, value => sprite.pointerPassThrough = value);
        }
    }

    private static void DrawAnimator(
        Rendering2DForm form,
        SpriteAnimator2D animator
    ) {
        form.Reference("Animation", animator.animation, value => animator.animation = value, "Edit Animation");
        if (animator.animation is { isMissing: false } animation)
        {
            SpriteAnimationClip2D[] clips = animation.clips;
            int index = Array.FindIndex(clips, clip => clip.id == animator.clipId);
            if (clips.Length == 0)
            {
                form.Hint("The animation library is empty. Open it to create a clip.");
            }
            else if (form.Index("Clip", ref index, clips.Select(ClipName).ToArray()))
            {
                animator.clipId = clips[index].id;
                form.changed = true;
            }
        }
        form.Property("Play On Start", animator.playOnStart, value => animator.playOnStart = value);
        form.Property("Speed", animator.speed, value => animator.speed = value, 0);
    }

    private static string ClipName(SpriteAnimationClip2D clip)
        => string.IsNullOrWhiteSpace(clip.name) ? "Unnamed clip" : clip.name;

    private static void DrawTilemap(
        Rendering2DForm form,
        TilemapRenderer2D map
    ) {
        form.Reference("Tilemap", map.tilemap, value => map.tilemap = value, "Edit Tilemap");
        form.Reference("Material", map.material, value => map.material = value);
        form.Property("Color", map.color, value => map.color = value);
        form.Property("Blend Mode", map.blendMode, value => map.blendMode = value);
        form.Property("Sampling", map.sampling, value => map.sampling = value);
        form.Sorting(map.sortingLayer, value => map.sortingLayer = value);
        form.Property("Order In Layer", map.orderInLayer, value => map.orderInLayer = value);
        form.Property("Receive Lighting", map.receiveLighting, value => map.receiveLighting = value);
        if (map.receiveLighting)
        {
            form.Reference("Normal Map", map.normalMap, value => map.normalMap = value);
            form.Reference("Emission Map", map.emissionMap, value => map.emissionMap = value);
            form.Property("Emission Color", map.emissionColor, value => map.emissionColor = value);
            form.Styles(map.lightBlendStyles, value => map.lightBlendStyles = value);
        }
    }

    private static void DrawMask(
        Rendering2DForm form,
        SpriteMask2D mask
    ) {
        form.Property("Sprite", mask.sprite, value => mask.sprite = value);
        form.Property("Primitive", mask.primitive, value => mask.primitive = value);
        form.Reference("Material", mask.material, value => mask.material = value);
        form.Property("Size", mask.size, value => mask.size = value);
        form.Property("Pivot", mask.pivot, value => mask.pivot = value);
        form.Property("Pixels Per Unit", mask.pixelsPerUnit, value => mask.pixelsPerUnit = value, 0);
        form.Property("Flip X", mask.flipX, value => mask.flipX = value);
        form.Property("Flip Y", mask.flipY, value => mask.flipY = value);
        form.Property("Sampling", mask.sampling, value => mask.sampling = value);
        form.Property("Alpha Cutoff", mask.alphaCutoff, value => mask.alphaCutoff = value, 0, 1);
        form.Sorting(mask.sortingLayer, value => mask.sortingLayer = value);
        form.Property("Front Order", mask.frontOrder, value => mask.frontOrder = value);
        form.Property("Back Order", mask.backOrder, value => mask.backOrder = value);
        if (form.Advanced())
        {
            form.Hint("Padding expands culling bounds without changing mask coverage.");
            form.Property("Bounds Padding", mask.boundsPadding, value => mask.boundsPadding = value, 0);
        }
    }

    private static void DrawCamera(
        Rendering2DForm form,
        Camera2D camera
    ) {
        form.Heading("Camera Stack");
        form.Property("Composition", camera.composition, value => camera.composition = value);
        string stack = camera.stackId;
        if (form.Text("Stack ID", ref stack))
        {
            camera.stackId = stack;
            form.changed = true;
        }
        if (camera.composition == CameraComposition2D.Base)
        {
            form.Heading("Output");
            form.Property("Primary", camera.primary, value => camera.primary = value);
            form.Property("Render To Backbuffer", camera.renderToBackbuffer, value => camera.renderToBackbuffer = value);
            form.Property("Clear Target", camera.clearTarget, value => camera.clearTarget = value);
            if (camera.clearTarget)
            {
                form.Property("Clear Color", camera.clearColor, value => camera.clearColor = value);
            }
        }
        form.Heading("Lens & Visibility");
        form.Property("Orthographic Size", camera.orthographicSize, value => camera.orthographicSize = value, 0.0001);
        Rect viewport = camera.viewport;
        float x = viewport.x;
        float y = viewport.y;
        float width = viewport.width;
        float height = viewport.height;
        bool resized = form.Float("Viewport X", ref x) | form.Float("Viewport Y", ref y);
        resized |= form.Float("Viewport Width", ref width) | form.Float("Viewport Height", ref height);
        if (resized)
        {
            camera.viewport = new Rect(x, y, width, height);
            form.changed = true;
        }
        form.Unsigned("Culling Mask", camera.cullingMask.value, value => camera.cullingMask = new GameLayerMask(value));
        form.Property("Priority", camera.priority, value => camera.priority = value);
        form.Property("Pixel Perfect", camera.pixelPerfect, value => camera.pixelPerfect = value);
        if (camera.pixelPerfect)
        {
            form.Property("Integer Scale", camera.integerScale, value => camera.integerScale = value);
            form.Property("Reference Resolution", camera.referenceResolution, value => camera.referenceResolution = value);
        }
        form.Reference("Post Process", camera.postProcess, value => camera.postProcess = value, "Edit Post Process");
    }

    private static void DrawLight(
        Rendering2DForm form,
        Light2D light
    ) {
        form.Heading("Light");
        form.Property("Kind", light.kind, value => light.kind = value);
        form.Property("Color", light.color, value => light.color = value);
        form.Property("Intensity", light.intensity, value => light.intensity = value, 0);
        form.Property("Blend Style", light.blendStyle, value => light.blendStyle = value);
        if (light.kind == LightKind2D.Global)
        {
            form.Hint("Global lights affect the entire culling mask and have no range, cookie or shadow controls.");
        }
        else
        {
            form.Heading("Influence");
            form.Property("Range", light.range, value => light.range = value, 0.0001);
            form.Property("Falloff", light.falloff, value => light.falloff = value, 0.01);
            form.Reference("Cookie", light.cookie, value => light.cookie = value);
            if (light.kind == LightKind2D.Spot)
            {
                form.Property("Spot Angle", light.spotAngle, value => light.spotAngle = value, 0.1, 179.9);
            }
            if (light.kind == LightKind2D.Freeform)
            {
                form.Points(light.shape, value => light.shape = value);
            }
            form.Heading("Shadows");
            form.Property("Cast Shadows", light.castShadows, value => light.castShadows = value);
            if (light.castShadows)
            {
                form.Property("Shadow Softness", light.shadowSoftness, value => light.shadowSoftness = value, 0, 1);
            }
        }
        form.Heading("Filtering");
        form.Property("Normal Intensity", light.normalIntensity, value => light.normalIntensity = value, 0);
        form.Unsigned("Culling Mask", light.cullingMask.value, value => light.cullingMask = new GameLayerMask(value));
    }
}
