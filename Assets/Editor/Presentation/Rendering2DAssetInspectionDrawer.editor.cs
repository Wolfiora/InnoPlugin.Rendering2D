using System;
using Avalonia.Controls;
using InnoEditor.Aavalonia;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Builds an Inspector over a detached draft or an installed asset's published value.
/// </summary>
/// <typeparam name="TAsset">
/// The native source type used by this layout.
/// </typeparam>
public abstract class Rendering2DDocumentInspector<TAsset> : EditorInspector where TAsset : AssetObject
{
    /// <inheritdoc/>
    protected sealed override void BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        EditorContext context
    ) {
        if (target.assetPath is not { } path)
            return;
        var document = new Rendering2DDocumentView<TAsset>(context, target, path);
        if (document.Read() is not { } value)
        {
            content.AddView<Control>(_ => AvaloniaInspectorControls.CreateHelpBox<Control>("Asset not available."));
            return;
        }

        string guidance = document.isReadOnly
            ? "Installed Plugin asset · copy to the project to edit"
            : "Save publishes draft changes to the source.";
        content.AddView<Control>(_ => AvaloniaInspectorControls.CreateHelpBox<Control>(guidance));
        if (document.saveError is { } error)
        {
            content.AddView<Control>(_ => AvaloniaInspectorControls.CreateHelpBox<Control>("Cannot save: " + error));
        }
        AddReferences(content, document, value);
        content.AddView<Control>(submit => CreateView(document, value, submit));
    }

    /// <summary>
    /// Creates the controls for the current Inspector interval.
    /// </summary>
    /// <param name="document">
    /// Source and transaction access for the current selection.
    /// </param>
    /// <param name="value">
    /// Initial value; edits must be submitted against the current draft.
    /// </param>
    /// <param name="submit">
    /// Host-owned callback queue that retires with the Inspector selection.
    /// </param>
    /// <returns>
    /// The unparented Inspector body.
    /// </returns>
    protected abstract Control CreateView(
        Rendering2DDocumentView<TAsset> document,
        TAsset value,
        Action<Action> submit
    );

    /// <summary>
    /// Adds asset reference and navigation controls owned by the host.
    /// </summary>
    /// <param name="content">
    /// The current Inspector body.
    /// </param>
    /// <param name="document">
    /// The current asset selection.
    /// </param>
    /// <param name="value">
    /// The selected asset's current value.
    /// </param>
    protected virtual void AddReferences(
        EditorPanelContent content,
        Rendering2DDocumentView<TAsset> document,
        TAsset value
    ) {}

    internal static void SelectAsset(
        EditorContext context,
        AssetObject asset
    ) {
        EditorObjectReference reference = EditorObjectReference.Capture(asset);
        _ = context.actions.Execute(new EditorActionRequest("editor/select", [reference]));
    }
}

/// <summary>
/// Connects a native document layout to the active authoring generation.
/// </summary>
/// <typeparam name="TAsset">
/// The native source type.
/// </typeparam>
public sealed class Rendering2DDocumentView<TAsset> where TAsset : AssetObject
{
    internal Rendering2DDocumentView(
        EditorContext context,
        EditorInspectorTarget target,
        AssetPath path
    ) {
        this.context = context;
        this.target = target;
        this.path = path;
    }

    internal EditorContext context { get; }
    internal EditorInspectorTarget target { get; }
    internal AssetPath path { get; }
    internal bool isReadOnly => target.isReadOnly || target.documentID == Guid.Empty;
    internal string? saveError => isReadOnly ? null : Documents().GetSaveError(target.documentID);

    internal TAsset? Read()
        => isReadOnly
            ? Assets.TryLoad(path, out TAsset? asset) && asset is { isMissing: false } ? asset : null
            : Documents().ReadDraft<TAsset>(target.documentID);

    internal void Edit(
        string name,
        Action<TAsset> edit,
        string? mergeKey = null
    ) {
        if (!isReadOnly)
            Documents().EditDraft(target.documentID, name, edit, mergeKey);
    }

    internal void Gesture(
        Guid owner,
        string name,
        Action<TAsset> edit
    ) {
        if (!isReadOnly)
            Documents().UpdateGesture(target.documentID, owner, name, edit);
    }

    internal void FinishGesture(Guid owner)
    {
        if (!isReadOnly && context.modules.TryGet(out Rendering2DAssetDocumentModule? documents))
            documents.CompleteGesture(target.documentID, owner);
    }

    internal void Reference<TReference>(
        EditorPanelContent content,
        string label,
        TReference? value,
        Action<TAsset, TReference?> set
    ) where TReference : AssetObject {
        if (value is { isMissing: false })
        {
            EditorObjectReference reference = EditorObjectReference.Capture(value);
            content.AddButton("Inspect " + label, () => _ = context.actions.Execute(
                new EditorActionRequest("editor/select", [reference])
            ));
        }

        if (isReadOnly)
            return;
        string? token = value is null
            ? null
            : $"asset/{value.identity.persistentID:D}/{EditorAssets.CaptureProperties(value).stableTypeID:D}";
        content.AddAssetReference<TReference>(label, token, next =>
        {
            TReference? resolved = null;
            if (next is not null)
            {
                string[] parts = next.Split('/');
                if (parts is not ["asset", var identity, _] || !Guid.TryParse(identity, out Guid id)
                    || !Assets.TryLoad(id, out resolved))
                    return;
            }
            Edit("Assign " + label, asset => set(asset, resolved));
        }, path);
    }

    private Rendering2DAssetDocumentModule Documents() => context.modules.Get<Rendering2DAssetDocumentModule>();
}

/// <summary>
/// Presents native post-process controls.
/// </summary>
[EditorInspector(typeof(PostProcessProfile2DAsset))]
public sealed class PostProcessProfileInspector : Rendering2DDocumentInspector<PostProcessProfile2DAsset>
{
    /// <inheritdoc/>
    protected override Control CreateView(
        Rendering2DDocumentView<PostProcessProfile2DAsset> document,
        PostProcessProfile2DAsset value,
        Action<Action> submit
    ) {
        var view = new Rendering2DDocumentFields<PostProcessProfile2DAsset>(document, submit);
        view.Section("Color and Tone");
        view.Float("Exposure", value.exposure, (asset, next) => asset.exposure = next);
        view.Float("Contrast", value.contrast, (asset, next) => asset.contrast = next, 0.0001m);
        view.Float("Saturation", value.saturation, (asset, next) => asset.saturation = next, 0);
        view.Toggle("Tone Mapping", value.toneMapping, (asset, next) => asset.toneMapping = next);
        view.Section("Bloom");
        view.Float("Intensity", value.bloomIntensity, (asset, next) => asset.bloomIntensity = next, 0);
        view.Float("Threshold", value.bloomThreshold, (asset, next) => asset.bloomThreshold = next, 0);
        view.Integer("Levels", value.bloomLevels, (asset, next) => asset.bloomLevels = next, 1, 8);
        view.Float("Scatter", value.bloomScatter, (asset, next) => asset.bloomScatter = next, 0, 1);
        view.Section("Screen Effects");
        view.Float("Vignette", value.vignette, (asset, next) => asset.vignette = next, 0, 1);
        view.Integer("Pixelation", value.pixelation, (asset, next) => asset.pixelation = next, 1);
        return view.fields;
    }
}
