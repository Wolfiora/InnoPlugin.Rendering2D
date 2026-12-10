using System;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Scene;
using InnoEngine.Assets;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Composes host-owned scene property rows and 2D authoring controls.
/// </summary>
public abstract class Rendering2DComponentInspector : EditorInspector
{
    private readonly SceneQueries m_scenes;

    /// <summary>
    /// Creates a layout backed by the active scene property query.
    /// </summary>
    /// <param name="scenes">
    /// Owner of scene property snapshots.
    /// </param>
    protected Rendering2DComponentInspector(SceneQueries scenes) => m_scenes = scenes;

    internal static void Rows(
        EditorPanelContent content,
        string[] properties
    ) {
        foreach (string property in properties)
            content.AddPropertyRow(property);
    }

    internal void Sorting(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        content.AddLabel("Sorting");
        SortingLayer2DDefinition[] layers = Settings.Get<Rendering2DProjectSettings>(Rendering2DProjectSettings.id).sortingLayers;
        Choose(content, target, context, "sortingLayer", "Sorting Layer", layers.Select(layer => new Choice(layer.localId, layer.name)).ToArray());
        content.AddLabel("Manage layers in Project Settings → Rendering → 2D.");
    }

    internal void Choose(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context,
        string name,
        string label,
        Choice[] choices
    ) {
        if (target.reference is not { } reference || GetProperty(target, name) is not { json: { } json } snapshot)
            return;
        string? current = JsonSerializer.Deserialize<string>(json);
        content.AddView<Control>(submit =>
        {
            var picker = new ComboBox
            {
                ItemsSource = choices,
                SelectedItem = choices.FirstOrDefault(choice => choice.id == current),
                PlaceholderText = string.IsNullOrEmpty(current) ? "Choose " + label : "Missing · " + current,
                IsEnabled = !snapshot.inspection.isReadOnly
            };
            picker.SelectionChanged += (
                _,
                _
            ) =>
            {
                if (picker.SelectedItem is not Choice choice || choice.id == current)
                    return;
                submit(() =>
                {
                    if (GetProperty(target, name) is not { json: not null } live
                        || live.inspection.isReadOnly || live.contracts.Count == 0
                        || live.json == JsonSerializer.Serialize(choice.id))
                        return;
                    var assignment = new ScenePropertyAssignment
                    {
                        property = name,
                        valueContract = live.contracts[0].contract,
                        json = JsonSerializer.Serialize(choice.id)
                    };
                    _ = context.actions.Execute(context.actions.CreateRequest(SceneActionIDs.SET_PROPERTY, assignment, [reference]));
                });
            };
            return AvaloniaInspectorControls.CreateRow<Control>(label, picker);
        });
    }

    internal TAsset? ReadAsset<TAsset>(
        EditorInspectorTarget target,
        string name
    ) where TAsset : AssetObject
    {
        if (GetProperty(target, name)?.json is not { } json)
            return null;
        string[]? token = JsonSerializer.Deserialize<string>(json)?.Split('/');
        return token is ["asset", var id, _] && Guid.TryParse(id, out Guid assetID)
            && Assets.TryLoad(assetID, out TAsset? asset) ? asset : null;
    }

    internal static void Navigate(
        EditorPanelContent content,
        EditorContext context,
        string title,
        AssetObject asset
    ) {
        EditorObjectReference reference = EditorObjectReference.Capture(asset);
        content.AddButton(title, () => _ = context.actions.Execute(new EditorActionRequest("editor/select", [reference])));
    }

    private ScenePropertySnapshot? GetProperty(
        EditorInspectorTarget target,
        string name
    ) => target.reference is { } reference
        ? m_scenes.GetProperties(reference).FirstOrDefault(property => property.inspection.name == name)
        : null;

    internal sealed record Choice(
        string id,
        string label
    ) {
        public override string ToString() => label;
    }
}

/// <summary>
/// Arranges the SpriteRenderer2D authoring fields.
/// </summary>
/// <param name="scenes">
/// Owner of scene property snapshots.
/// </param>
[EditorInspector(typeof(SpriteRenderer2D))]
public sealed class SpriteRendererInspector(SceneQueries scenes) : Rendering2DComponentInspector(scenes)
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        Rows(content, ["sprite", "primitive", "drawMode", "size", "pivot", "pixelsPerUnit", "flipX", "flipY", "sampling", "material", "color", "blendMode"]);
        if (ReadAsset<InnoEngine.Rendering.MaterialAsset>(target, "material") is not { isMissing: false })
            content.AddLabel("Assign a Sprite Material to render this object.");
        Sorting(content, target, context);
        Rows(content, ["orderInLayer", "maskInteraction", "receiveLighting", "normalMap", "emissionMap", "emissionColor", "lightBlendStyles"]);
        content.AddLabel("Advanced");
        Rows(content, ["boundsPadding", "pointerPassThrough"]);
    }
}

/// <summary>
/// Arranges the SpriteAnimator2D authoring fields.
/// </summary>
/// <param name="scenes">
/// Owner of scene property snapshots.
/// </param>
[EditorInspector(typeof(SpriteAnimator2D))]
public sealed class SpriteAnimatorInspector(SceneQueries scenes) : Rendering2DComponentInspector(scenes)
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        Rows(content, ["animation"]);
        if (ReadAsset<SpriteAnimation2DAsset>(target, "animation") is { isMissing: false } animation)
        {
            if (animation.clips.Length == 0)
                content.AddLabel("The animation library is empty. Open it to create a clip.");
            else
                Choose(
                    content,
                    target,
                    context,
                    "clipId",
                    "Clip",
                    animation.clips.Select(clip => new Choice(clip.id, string.IsNullOrWhiteSpace(clip.name) ? "Unnamed clip" : clip.name)).ToArray()
                );
            Navigate(content, context, "Edit Animation", animation);
        }
        Rows(content, ["playOnStart", "speed"]);
    }
}

/// <summary>
/// Arranges the ParticleSystem2D authoring fields.
/// </summary>
/// <param name="scenes">
/// Owner of scene property snapshots.
/// </param>
[EditorInspector(typeof(ParticleSystem2D))]
public sealed class ParticleSystemInspector(SceneQueries scenes) : Rendering2DComponentInspector(scenes)
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        Rows(content, ["effect", "playOnStart", "seed"]);
        if (ReadAsset<ParticleEffect2DAsset>(target, "effect") is { isMissing: false } effect)
            Navigate(content, context, "Edit Particle Effect", effect);
        Sorting(content, target, context);
        Rows(content, ["orderInLayer"]);
    }
}

/// <summary>
/// Arranges the SpriteMask2D authoring fields.
/// </summary>
/// <param name="scenes">
/// Owner of scene property snapshots.
/// </param>
[EditorInspector(typeof(SpriteMask2D))]
public sealed class SpriteMaskInspector(SceneQueries scenes) : Rendering2DComponentInspector(scenes)
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        Rows(content, ["sprite", "primitive", "material", "size", "pivot", "pixelsPerUnit", "flipX", "flipY", "sampling", "alphaCutoff"]);
        Sorting(content, target, context);
        Rows(content, ["frontOrder", "backOrder"]);
        content.AddLabel("Advanced");
        Rows(content, ["boundsPadding"]);
    }
}

/// <summary>
/// Arranges the SortingGroup2D authoring fields.
/// </summary>
/// <param name="scenes">
/// Owner of scene property snapshots.
/// </param>
[EditorInspector(typeof(SortingGroup2D))]
public sealed class SortingGroupInspector(SceneQueries scenes) : Rendering2DComponentInspector(scenes)
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        Sorting(content, target, context);
        Rows(content, ["orderInLayer"]);
    }
}

/// <summary>
/// Arranges the TilemapRenderer2D authoring fields.
/// </summary>
/// <param name="scenes">
/// Owner of scene property snapshots.
/// </param>
[EditorInspector(typeof(TilemapRenderer2D))]
public sealed class TilemapRendererInspector(SceneQueries scenes) : Rendering2DComponentInspector(scenes)
{
    /// <inheritdoc/>
    protected override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        Rows(content, ["tilemap", "material", "color", "blendMode", "sampling"]);
        if (ReadAsset<Tilemap2DAsset>(target, "tilemap") is { isMissing: false } tilemap)
            Navigate(content, context, "Edit Tilemap", tilemap);
        Sorting(content, target, context);
        Rows(content, ["orderInLayer", "receiveLighting", "normalMap", "emissionMap", "emissionColor", "lightBlendStyles"]);
    }
}
