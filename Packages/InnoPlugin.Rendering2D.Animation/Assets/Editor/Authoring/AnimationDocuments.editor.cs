using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Animation;

[EditorModule("rendering2d.animation.documents")]
public sealed class AnimationDocuments : EditorModule
{
    public const string EXTENSION = ".ianimation2d";
    internal const string ID = "rendering2d.animation.documents";
    internal const string HISTORY = "rendering2d.animation.edit";
    private const string DRAFT = "draft";
    private const string SAVED = "saved";
    private const string FINGERPRINT = "source-fingerprint";
    private const string ERROR = "source-error";
    private const string IMPORT_PENDING = "import-pending";
    private IDisposable? m_registration;

    public static string Revision(EditorDocumentContext document)
        => document.TryGetViewParameter(DRAFT, out string draft)
           ? draft
           : throw new InvalidOperationException("The animation document has not been opened.");

    public static string Diagnostic(EditorDocumentContext document)
        => document.TryGetViewParameter(ERROR, out string error) ? error : string.Empty;

    public static TAsset Read<TAsset>(EditorDocumentContext document)
        where TAsset : AssetObject
            => EditorAssets.DecodeNative<TAsset>(Convert.FromBase64String(Revision(document)));

    public static bool IsUnified(EditorDocumentContext document)
        => Path.GetExtension(AssetPath.Parse(document.assetPath).localPath).Equals(EXTENSION, StringComparison.OrdinalIgnoreCase);

    protected override void OnStart(EditorContext context)
        => m_registration = context.documents.RegisterProvider(new Provider(context));

    protected override void OnStop(EditorContext context)
    {
        m_registration?.Dispose();
        m_registration = null;
    }

    internal static EditorDocumentContext? Find(
        IEditorDocumentService documents,
        Guid documentID,
        string extension
    ) => documents.documents.FirstOrDefault(document => (
        document.documentID == documentID && document.isProviderAvailable && document.providerID == ID
        && Path.GetExtension(AssetPath.Parse(document.assetPath).localPath)
            .Equals(extension, StringComparison.OrdinalIgnoreCase)
    ));

    internal static EditorDocumentContext? FindController(
        IEditorDocumentService documents,
        Guid documentID
    ) => Find(documents, documentID, EXTENSION) ?? Find(documents, documentID, ".ianimatorcontroller");

    internal static void Record(
        IEditorDocumentService documents,
        IEditorHistory history,
        EditorDocumentContext document,
        string name,
        AssetObject value
    ) => Record(documents, history, document, name, Revision(document), Encode(value));

    internal static void Install(
        IEditorDocumentService service,
        EditorDocumentContext document,
        string value
    ) {
        bool dirty = !document.TryGetViewParameter(SAVED, out string saved) || saved != value
                     || (document.TryGetViewParameter(IMPORT_PENDING, out string pending) && pending == "true");
        if (!dirty)
        {
            dirty = !MatchesSource(document);
        }
        document.SetViewParameter(DRAFT, value);
        service.SetDirty(document.documentID, dirty);
    }

    private static void Record(
        IEditorDocumentService documents,
        IEditorHistory history,
        EditorDocumentContext document,
        string name,
        string before,
        string after
    ) {
        if (before == after)
        {
            return;
        }
        var snapshot = new JsonObject
        {
            ["document"] = document.documentID.ToString("D"),
            ["before"] = before,
            ["after"] = after
        };
        var change = new EditorHistoryChange(HISTORY, EditorHistoryPayload.FromBytes(Encoding.UTF8.GetBytes(snapshot.ToJsonString())));
        Install(documents, document, after);
        try
        {
            history.RecordApplied(name, change);
        }
        catch
        {
            Install(documents, document, before);
            change.Dispose();
            throw;
        }
    }

    private static string Encode(AssetObject asset) => Convert.ToBase64String(EditorAssets.EncodeNative(asset));

    private static bool MatchesSource(EditorDocumentContext document)
    {
        try
        {
            if (document.TryGetViewParameter(FINGERPRINT, out string hash)
                && EditorAssets.ReadNativeSource(AssetPath.Parse(document.assetPath)).contentHash == hash
            ) {
                document.SetViewParameter(ERROR, string.Empty);
                return true;
            }
            document.SetViewParameter(
                ERROR,
                "Source changed outside the Editor. The draft is retained; Revert to use the on-disk version."
            );
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            document.SetViewParameter(ERROR, error.Message);
        }
        return false;
    }

    private static string ReadRevision(
        AssetPath path,
        byte[] bytes
    ) => Path.GetExtension(path.localPath).Equals(".ispriteclip2d", StringComparison.OrdinalIgnoreCase)
         ? Encode(EditorAssets.DecodeNative<SpriteClip2D>(bytes))
         : Encode(EditorAssets.DecodeNative<SpriteAnimatorController2D>(bytes));

    internal sealed record Snapshot(
        Guid document,
        string before,
        string after
    );

    private sealed class Provider(EditorContext context) : EditorDocumentProvider
    {
        public override string id => ID;
        public override bool supportsRevert => true;

        public override bool CanOpen(string assetPath)
        {
            AssetPath path = AssetPath.Parse(assetPath);
            string extension = Path.GetExtension(path.localPath);
            return path.source == AssetSourceID.project
                   && (extension.Equals(".ispriteclip2d", StringComparison.OrdinalIgnoreCase)
                       || extension.Equals(EXTENSION, StringComparison.OrdinalIgnoreCase)
                       || extension.Equals(".ianimatorcontroller", StringComparison.OrdinalIgnoreCase));
        }

        public override void Open(EditorDocumentContext document)
        {
            if (!document.TryGetViewParameter(FINGERPRINT, out _))
            {
                AdoptSource(document, recordHistory: false);
            }
        }

        public override bool Save(EditorDocumentContext document)
        {
            if (!document.isDirty)
            {
                bool matches = MatchesSource(document);
                if (!matches)
                {
                    context.documents.SetDirty(document.documentID);
                }
                return matches;
            }

            if (!document.TryGetViewParameter(FINGERPRINT, out string hash))
            {
                return false;
            }

            try
            {
                string draft = Revision(document);
                (string newHash, bool imported) = EditorAssets.SaveNativeSource(
                    AssetPath.Parse(document.assetPath),
                    Convert.FromBase64String(draft),
                    hash
                );
                document.SetViewParameter(FINGERPRINT, newHash);
                document.SetViewParameter(IMPORT_PENDING, imported ? string.Empty : "true");
                if (!imported)
                {
                    document.SetViewParameter(ERROR, "Source saved, but import failed. The draft is retained.");
                    return false;
                }
                document.SetViewParameter(SAVED, draft);
                document.SetViewParameter(ERROR, string.Empty);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                document.SetViewParameter(ERROR, error.Message);
                return false;
            }
        }

        public override bool Revert(EditorDocumentContext document)
        {
            try
            {
                AdoptSource(document, recordHistory: true);
                return true;
            }
            catch (Exception error) when (error is IOException
                                          or UnauthorizedAccessException
                                          or InvalidOperationException
                                          or FormatException)
            {
                document.SetViewParameter(ERROR, error.Message);
                return false;
            }
        }

        private void AdoptSource(
            EditorDocumentContext document,
            bool recordHistory
        ) {
            AssetPath path = AssetPath.Parse(document.assetPath);
            AssetSourceSnapshot source = EditorAssets.ReadNativeSource(path);
            if (source.isReadOnly)
            {
                throw new InvalidOperationException("The animation document is read-only.");
            }
            string revision = ReadRevision(path, source.bytes);
            if (recordHistory)
            {
                Record(context.documents, context.history, document, "Revert Animation", Revision(document), revision);
            }
            document.SetViewParameter(SAVED, revision);
            document.SetViewParameter(DRAFT, revision);
            document.SetViewParameter(FINGERPRINT, source.contentHash);
            document.SetViewParameter(IMPORT_PENDING, string.Empty);
            document.SetViewParameter(ERROR, string.Empty);
        }
    }
}
