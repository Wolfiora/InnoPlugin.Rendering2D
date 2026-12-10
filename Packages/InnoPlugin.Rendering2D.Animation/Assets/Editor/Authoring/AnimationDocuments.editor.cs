using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Inno.Plugin.Rendering2D.Sprites;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Animation;

[EditorModule("rendering2d.animation.documents")]
public sealed class AnimationDocuments : EditorModule
{
    internal const string ID = "rendering2d.animation.documents";
    internal const string HISTORY = "rendering2d.animation.edit";
    private const string DRAFT = "draft";
    private const string SAVED = "saved";
    private const string FINGERPRINT = "source-fingerprint";
    private const string ERROR = "source-error";
    private const string IMPORT_PENDING = "import-pending";
    private IDisposable? m_registration;

    protected override void OnStart(EditorContext context)
        => m_registration = context.documents.RegisterProvider(new Provider(context));

    protected override void OnStop(EditorContext context)
    {
        m_registration?.Dispose();
        m_registration = null;
    }

    public static string Revision(EditorDocumentContext document)
        => document.TryGetViewParameter(DRAFT, out string draft)
            ? draft
            : throw new InvalidOperationException("The animation document has not been opened.");

    public static string Diagnostic(EditorDocumentContext document)
        => document.TryGetViewParameter(ERROR, out string error) ? error : string.Empty;

    public static TAsset Read<TAsset>(EditorDocumentContext document) where TAsset : AssetObject
        => EditorAssets.DecodeNative<TAsset>(Convert.FromBase64String(Revision(document)));

    internal static EditorDocumentContext? Find(
        IEditorDocumentService documents,
        Guid documentID,
        string extension
    ) => documents.documents.FirstOrDefault(document =>
        document.documentID == documentID && document.isProviderAvailable && document.providerID == ID
        && Path.GetExtension(AssetPath.Parse(document.assetPath).localPath)
            .Equals(extension, StringComparison.OrdinalIgnoreCase));

    internal static void Record(
        IEditorDocumentService documents,
        IEditorHistory history,
        EditorDocumentContext document,
        string name,
        AssetObject value
    ) => Record(documents, history, document, name, Revision(document), Encode(value));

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

    private static string Encode(AssetObject asset) => Convert.ToBase64String(EditorAssets.EncodeNative(asset));

    private static bool MatchesSource(EditorDocumentContext document)
    {
        try
        {
            if (document.TryGetViewParameter(FINGERPRINT, out string hash)
                && EditorAssets.ReadNativeSource(AssetPath.Parse(document.assetPath)).contentHash == hash)
            {
                document.SetViewParameter(ERROR, string.Empty);
                return true;
            }
            document.SetViewParameter(ERROR, "Source changed outside the Editor. The draft is retained; Revert to use the on-disk version.");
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

    internal sealed record Snapshot(Guid document, string before, string after);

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
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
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

[EditorAction(
    EditSpriteClipAction.ID,
    transactional = true,
    description = "Edits an open sprite animation clip without saving the source."
)]
public sealed class EditSpriteClipAction(IEditorDocumentService documents) : EditorArgumentAction<SpriteClipEdit>
{
    public const string ID = "rendering2d.animation/edit-clip";

    protected override EditorActionResult Execute(EditorActionArgumentContext<SpriteClipEdit> action)
    {
        SpriteClipEdit edit = action.argument;
        EditorDocumentContext? document = AnimationDocuments.Find(documents, edit.documentID, ".ispriteclip2d");
        if (document is null)
        {
            return Invalid("Open an Animation Clip before editing it.");
        }

        SpriteClip2D clip = AnimationDocuments.Read<SpriteClip2D>(document);
        string name;
        switch (edit.kind)
        {
            case SpriteClipEditKind.Settings:
                if (edit.sampleRate is < 1 or > 240 || edit.frameCount < 1
                    || clip.keys.Any(key => key.frame >= edit.frameCount))
                {
                    return Invalid("Choose 1–240 samples per second and a length that includes every key.");
                }
                clip.sampleRate = edit.sampleRate;
                clip.frameCount = edit.frameCount;
                clip.loop = edit.loop;
                name = "Edit Clip Settings";
                break;

            case SpriteClipEditKind.SetKey:
                if (edit.frame < 0 || edit.frame >= clip.frameCount
                    || !Assets.TryLoad(edit.spriteID, out SpriteAsset? sprite) || sprite is not { isMissing: false })
                {
                    return Invalid("Choose a Sprite and a frame within the clip.");
                }
                SpriteKey2D key = clip.keys.FirstOrDefault(key => key.frame == edit.frame);
                if (key.id == Guid.Empty)
                {
                    key = new SpriteKey2D();
                }
                ReplaceKey(clip, key with { frame = edit.frame, sprite = sprite });
                name = "Set Sprite Key";
                break;

            case SpriteClipEditKind.MoveKey:
                SpriteKey2D moving = clip.keys.FirstOrDefault(key => key.id == edit.keyID);
                if (moving.id == Guid.Empty || edit.frame < 0 || edit.frame >= clip.frameCount)
                {
                    return Invalid("Choose an existing key and a destination frame within the clip.");
                }
                ReplaceKey(clip, moving with { frame = edit.frame });
                name = "Move Sprite Key";
                break;

            case SpriteClipEditKind.DeleteKey:
                if (edit.keyID == Guid.Empty || !clip.keys.Any(key => key.id == edit.keyID))
                {
                    return Invalid("Choose an existing key to delete.");
                }
                clip.keys = clip.keys.Where(key => key.id != edit.keyID).ToArray();
                name = "Delete Sprite Key";
                break;

            default:
                return Invalid("The clip edit kind is not supported.");
        }
        action.cancellationToken.ThrowIfCancellationRequested();
        AnimationDocuments.Record(documents, action.history, document, name, clip);
        return EditorActionResult.Success();
    }

    private static void ReplaceKey(
        SpriteClip2D clip,
        SpriteKey2D key
    ) => clip.keys = clip.keys.Where(old => old.frame != key.frame && old.id != key.id)
        .Append(key).OrderBy(old => old.frame).ToArray();

    private static EditorActionResult Invalid(string message)
        => EditorActionResult.Failure(EditorActionStatus.InvalidArguments, message);
}

public enum SpriteClipEditKind
{
    Settings,
    SetKey,
    MoveKey,
    DeleteKey
}

public sealed class SpriteClipEdit : ISerializable
{
    [SerializableProperty]
    public Guid documentID { get; set; }

    [SerializableProperty]
    public SpriteClipEditKind kind { get; set; }

    [SerializableProperty]
    public int frameCount { get; set; }

    [SerializableProperty]
    public int sampleRate { get; set; }

    [SerializableProperty]
    public bool loop { get; set; }

    [SerializableProperty]
    public int frame { get; set; }

    [SerializableProperty]
    public Guid spriteID { get; set; }

    [SerializableProperty]
    public Guid keyID { get; set; }
}

[EditorAction(
    EditSpriteAnimatorAction.ID,
    transactional = true,
    description = "Edits an open sprite animator controller without saving the source."
)]
public sealed class EditSpriteAnimatorAction(IEditorDocumentService documents) : EditorArgumentAction<SpriteAnimatorEdit>
{
    public const string ID = "rendering2d.animation/edit-animator";

    protected override EditorActionResult Execute(EditorActionArgumentContext<SpriteAnimatorEdit> action)
    {
        SpriteAnimatorEdit edit = action.argument;
        EditorDocumentContext? document = AnimationDocuments.Find(documents, edit.documentID, ".ianimatorcontroller");
        if (document is null)
        {
            return Invalid("Open an Animator Controller before editing it.");
        }

        SpriteAnimatorController2D controller = AnimationDocuments.Read<SpriteAnimatorController2D>(document);
        string historyName;
        switch (edit.kind)
        {
            case SpriteAnimatorEditKind.AddState:
                var added = new SpriteAnimatorState2D { name = string.IsNullOrWhiteSpace(edit.name) ? "New State" : edit.name.Trim() };
                controller.states = [.. controller.states, added];
                if (controller.defaultState == Guid.Empty)
                {
                    controller.defaultState = added.id;
                }
                historyName = "Add Animator State";
                break;

            case SpriteAnimatorEditKind.RenameState:
                if (!controller.TryGetState(edit.stateID, out var selected) || string.IsNullOrWhiteSpace(edit.name))
                {
                    return Invalid("Choose a state and enter its new name.");
                }
                ReplaceState(controller, selected with { name = edit.name.Trim() });
                historyName = "Rename Animator State";
                break;

            case SpriteAnimatorEditKind.SetDefaultState:
                if (!controller.TryGetState(edit.stateID, out _))
                {
                    return Invalid("Choose an existing state.");
                }
                controller.defaultState = edit.stateID;
                historyName = "Set Default State";
                break;

            case SpriteAnimatorEditKind.AssignMotion:
                if (!controller.TryGetState(edit.stateID, out var motionState))
                {
                    return Invalid("Choose an existing state.");
                }
                SpriteClip2D? motion = null;
                if (edit.motionID != Guid.Empty
                    && (!Assets.TryLoad(edit.motionID, out motion) || motion is not { isMissing: false }))
                {
                    return Invalid("Choose an existing Animation Clip.");
                }
                ReplaceState(controller, motionState with { motion = motion });
                historyName = "Assign State Motion";
                break;

            case SpriteAnimatorEditKind.AddBoolean:
                string parameterName = edit.name.Trim();
                if (parameterName.Length == 0 || controller.parameters.Any(parameter => parameter.name == parameterName))
                {
                    return Invalid("Enter a unique parameter name.");
                }
                controller.parameters = [.. controller.parameters, new() { name = parameterName, defaultValue = edit.value }];
                historyName = "Add Animator Parameter";
                break;

            case SpriteAnimatorEditKind.AddTransition:
                if (edit.stateID == edit.destinationID || !controller.TryGetState(edit.destinationID, out _)
                    || (edit.stateID != Guid.Empty && !controller.TryGetState(edit.stateID, out _))
                    || (edit.parameterID != Guid.Empty && !controller.parameters.Any(parameter => parameter.id == edit.parameterID))
                    || (edit.hasExitTime && (!float.IsFinite(edit.exitTime) || edit.exitTime < 0)))
                {
                    return Invalid("Choose valid transition states, a condition and a nonnegative exit time.");
                }
                controller.transitions = [.. controller.transitions, new()
                {
                    from = edit.stateID,
                    to = edit.destinationID,
                    hasExitTime = edit.hasExitTime,
                    exitTime = edit.hasExitTime ? edit.exitTime : 1f,
                    conditions = edit.parameterID == Guid.Empty ? [] : [new() { parameter = edit.parameterID, value = edit.value }]
                }];
                historyName = "Add Animator Transition";
                break;

            case SpriteAnimatorEditKind.DeleteTransition:
                if (edit.transitionID == Guid.Empty || !controller.transitions.Any(transition => transition.id == edit.transitionID))
                {
                    return Invalid("Choose an existing transition.");
                }
                controller.transitions = controller.transitions.Where(transition => transition.id != edit.transitionID).ToArray();
                historyName = "Delete Animator Transition";
                break;

            default:
                return Invalid("The controller edit kind is not supported.");
        }
        action.cancellationToken.ThrowIfCancellationRequested();
        AnimationDocuments.Record(documents, action.history, document, historyName, controller);
        return EditorActionResult.Success();
    }

    private static void ReplaceState(
        SpriteAnimatorController2D controller,
        SpriteAnimatorState2D state
    ) => controller.states = controller.states.Select(old => old.id == state.id ? state : old).ToArray();

    private static EditorActionResult Invalid(string message)
        => EditorActionResult.Failure(EditorActionStatus.InvalidArguments, message);
}

public enum SpriteAnimatorEditKind
{
    AddState,
    RenameState,
    SetDefaultState,
    AssignMotion,
    AddBoolean,
    AddTransition,
    DeleteTransition
}

public sealed class SpriteAnimatorEdit : ISerializable
{
    [SerializableProperty]
    public Guid documentID { get; set; }

    [SerializableProperty]
    public SpriteAnimatorEditKind kind { get; set; }

    [SerializableProperty]
    public string name { get; set; } = "";

    [SerializableProperty]
    public Guid stateID { get; set; }

    [SerializableProperty]
    public Guid motionID { get; set; }

    [SerializableProperty]
    public Guid destinationID { get; set; }

    [SerializableProperty]
    public Guid parameterID { get; set; }

    [SerializableProperty]
    public Guid transitionID { get; set; }

    [SerializableProperty]
    public bool value { get; set; }

    [SerializableProperty]
    public bool hasExitTime { get; set; }

    [SerializableProperty]
    public float exitTime { get; set; }
}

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
            || AnimationDocuments.Revision(document) != Expected(snapshot, direction))
        {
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
