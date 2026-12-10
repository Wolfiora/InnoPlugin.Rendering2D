using System;
using System.Linq;
using System.Text.Json;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D.Animation;

[EditorHistoryHandler(AnimationDocuments.HISTORY)]
public sealed class AnimationHistory : EditorHistoryHandler
{
    protected override void Validate(EditorHistoryChange change) => _ = Read(change);

    protected override EditorHistoryAvailability Query(
        EditorHistoryContext context,
        EditorHistoryChange change,
        EditorHistoryDirection direction
    ) {
        AnimationDocuments.Snapshot changeData = Read(change);
        EditorDocumentContext? document = Find(context.editor.documents, changeData.document);
        if (document is null)
        {
            return EditorHistoryAvailability.Unavailable("Reopen the animation document to use its history.");
        }
        return AnimationDocuments.Revision(document) == Expected(changeData, direction)
               ? EditorHistoryAvailability.Available()
               : EditorHistoryAvailability.Unavailable("The animation document changed outside this edit.");
    }

    protected override EditorHistoryResult Apply(
        EditorHistoryContext context,
        EditorHistoryChange change,
        EditorHistoryDirection direction
    ) {
        AnimationDocuments.Snapshot snapshot = Read(change);
        IEditorDocumentService documents = context.editor.documents;
        if (Find(documents, snapshot.document) is not { } document
            || AnimationDocuments.Revision(document) != Expected(snapshot, direction)
        ) {
            return EditorHistoryResult.Failure("The animation document changed outside this edit.");
        }
        string value = direction == EditorHistoryDirection.Undo ? snapshot.before : snapshot.after;
        AnimationDocuments.Install(documents, document, value);
        return EditorHistoryResult.Success();
    }

    private static string Expected(
        AnimationDocuments.Snapshot snapshot,
        EditorHistoryDirection direction
    ) => direction == EditorHistoryDirection.Undo ? snapshot.after : snapshot.before;

    private static EditorDocumentContext? Find(
        IEditorDocumentService documents,
        Guid id
    ) => documents.documents.FirstOrDefault(document => document.documentID == id && document.isProviderAvailable);

    private static AnimationDocuments.Snapshot Read(EditorHistoryChange change)
    {
        using JsonDocument data = JsonDocument.Parse(change.payload.ReadBytes());
        JsonElement root = data.RootElement;
        return new AnimationDocuments.Snapshot(
            root.GetProperty("document").GetGuid(),
            root.GetProperty("before").GetString() ?? throw new FormatException("Missing animation history baseline."),
            root.GetProperty("after").GetString() ?? throw new FormatException("Missing animation history edit.")
        );
    }
}
