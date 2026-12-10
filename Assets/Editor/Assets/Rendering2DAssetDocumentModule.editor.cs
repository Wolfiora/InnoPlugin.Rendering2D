using System;
using InnoEditor.Interactions;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Registers stable document ownership; typed drafts hydrate only after candidate publication.
/// </summary>
[EditorModule("rendering2d.asset-documents", order: 400)]
public sealed class Rendering2DAssetDocumentModule : EditorModule
{
    private IDisposable? m_registration;
    private Rendering2DAssetDocumentProvider? m_provider;

    /// <summary>
    /// Reads a detached copy of the active draft for the given document.
    /// </summary>
    /// <typeparam name="TAsset">
    /// The document's native asset type.
    /// </typeparam>
    /// <param name="documentID">
    /// Open Project document owned by this provider.
    /// </param>
    /// <returns>
    /// An asset copy that cannot change the draft unless submitted in an edit.
    /// </returns>
    public TAsset ReadDraft<TAsset>(Guid documentID) where TAsset : AssetObject
        => Provider().Read<TAsset>(documentID);

    /// <summary>
    /// Applies one detached edit and records its native snapshots in shared History.
    /// </summary>
    /// <typeparam name="TAsset">
    /// The document's native asset type.
    /// </typeparam>
    /// <param name="documentID">
    /// Open Project document owned by this provider.
    /// </param>
    /// <param name="name">
    /// Author-facing description of the edit.
    /// </param>
    /// <param name="edit">
    /// Mutates a detached copy of the current draft.
    /// </param>
    /// <param name="mergeKey">
    /// Optional History merge key for successive edits to the same field.
    /// </param>
    public void EditDraft<TAsset>(
        Guid documentID,
        string name,
        Action<TAsset> edit,
        string? mergeKey = null
    ) where TAsset : AssetObject => Provider().Edit(documentID, name, edit, mergeKey);

    /// <summary>
    /// Stages a detached edit as part of a continuous gesture.
    /// </summary>
    /// <typeparam name="TAsset">
    /// The document's native asset type.
    /// </typeparam>
    /// <param name="documentID">
    /// Open Project document owned by this provider.
    /// </param>
    /// <param name="owner">
    /// A unique identity shared by updates of this gesture.
    /// </param>
    /// <param name="name">
    /// Author-facing description of the gesture.
    /// </param>
    /// <param name="edit">
    /// Mutates a detached copy of the current draft.
    /// </param>
    public void UpdateGesture<TAsset>(
        Guid documentID,
        Guid owner,
        string name,
        Action<TAsset> edit
    ) where TAsset : AssetObject => Provider().UpdateGesture(documentID, owner, name, edit);

    /// <summary>
    /// Records a gesture's accumulated draft changes as one History entry.
    /// </summary>
    /// <param name="documentID">
    /// Open Project document owned by this provider.
    /// </param>
    /// <param name="owner">
    /// Identity used when staging the gesture.
    /// </param>
    public void CompleteGesture(
        Guid documentID,
        Guid owner
    ) => m_provider?.CompleteGesture(documentID, owner);

    /// <summary>
    /// Gets the latest failure from saving this document, if any.
    /// </summary>
    /// <param name="documentID">
    /// Open Project document owned by this provider.
    /// </param>
    /// <returns>
    /// Author-facing validation or save failure, or null.
    /// </returns>
    public string? GetSaveError(Guid documentID) => m_provider?.SaveError(documentID);

    private Rendering2DAssetDocumentProvider Provider()
        => m_provider ?? throw new InvalidOperationException("The 2D document provider is unavailable.");

    internal EditorHistoryAvailability QueryHistory(
        EditorHistoryChange change,
        EditorHistoryDirection direction
    ) => m_provider?.QueryHistory(change, direction) ?? EditorHistoryAvailability.Unavailable("The 2D asset draft provider is reloading.");
    internal EditorHistoryResult ApplyHistory(
        EditorHistoryChange change,
        EditorHistoryDirection direction
    ) => m_provider?.ApplyHistory(change, direction) ?? EditorHistoryResult.Failure("The 2D asset draft provider is reloading.");
    internal static void ValidateHistory(EditorHistoryChange change) => Rendering2DAssetDocumentProvider.ValidateHistory(change);
    internal bool TryMergeHistory(
        EditorHistoryChange older,
        EditorHistoryChange newer,
        out EditorHistoryChange? merged
    ) => Rendering2DAssetDocumentProvider.TryMergeHistory(older, newer, out merged);
    /// <inheritdoc />
    protected override void OnStart(EditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var provider = new Rendering2DAssetDocumentProvider(context.documents, context.history);
        m_registration = context.documents.RegisterProvider(provider);
        m_provider = provider;
    }

    /// <inheritdoc />
    protected override void OnUpdate(EditorContext context) => m_provider?.CompleteInactiveGestures();

    /// <inheritdoc />
    protected override void OnStop(EditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        m_provider?.RetireGestures();
        m_registration?.Dispose();
        m_registration = null;
        m_provider = null;
    }

    /// <inheritdoc />
    protected override void OnDispose()
    {
        m_registration?.Dispose();
        m_registration = null;
        m_provider = null;
    }
}
