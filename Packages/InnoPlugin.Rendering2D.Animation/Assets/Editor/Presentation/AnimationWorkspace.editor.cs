using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using InnoEngine.Scene;
using Inno.Plugin.Rendering2D.Sprites;

using DockEdge = Avalonia.Controls.Dock;

namespace Inno.Plugin.Rendering2D.Animation;

internal sealed partial class AnimationWorkspace : Border, IDisposable
{
    private const double WORKSPACE_INSET = 12;
    private const double SECTION_SPACING = 8;
    private readonly EditorContext m_context;
    private readonly Action<Action> m_submit;
    private readonly Func<SpriteAsset?>? m_sprite;
    private readonly Func<SpriteClip2D?>? m_motion;
    private readonly DispatcherTimer m_timer = new() { Interval = TimeSpan.FromMilliseconds(33) };

    private readonly TextBlock m_title = new()
    {
        FontWeight = FontWeight.SemiBold,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock m_status = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };
    private readonly ContentControl m_body = new();
    private SpriteClipPreview? m_preview;
    private EditorDocumentContext? m_document;
    private ulong? m_selectionVersion;
    private string? m_revision;
    private bool m_queued;
    private bool m_disposed;
    private int m_playhead;
    private Guid m_selectedKey;
    private int m_timelineMode;
    private Guid m_state;
    private Guid m_clipID;
    private int m_view;
    private long m_nextDocumentPoll;

    internal AnimationWorkspace(
        EditorContext context,
        Action<Action> submit,
        Func<SpriteAsset?>? sprite,
        Func<SpriteClip2D?>? motion
    ) {
        m_context = context;
        m_submit = submit;
        m_sprite = sprite;
        m_motion = motion;
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, SECTION_SPACING) };
        WrapPanel commands = Row(Button("Save", Save), Button("Revert", Revert));
        DockPanel.SetDock(commands, DockEdge.Right);
        header.Children.Add(commands);
        header.Children.Add(m_title);
        m_status.Margin = new Thickness(0, SECTION_SPACING, 0, 0);
        m_status.PropertyChanged += (
            _,
            args
        ) =>
        {
            if (args.Property == TextBlock.TextProperty)
            {
                m_status.IsVisible = !string.IsNullOrEmpty(m_status.Text);
            }
        };
        var layout = new DockPanel();
        DockPanel.SetDock(header, DockEdge.Top);
        DockPanel.SetDock(m_status, DockEdge.Bottom);
        layout.Children.Add(header);
        layout.Children.Add(m_status);
        layout.Children.Add(m_body);
        Padding = sprite is not null ? new Thickness(WORKSPACE_INSET) : default;
        Child = layout;
        m_title.Text = sprite is not null ? "Select an Animation asset" : "Select a legacy Animator Controller";
        m_timer.Tick += QueueRefresh;
        m_timer.Start();
    }

    public void Dispose()
    {
        m_disposed = true;
        m_timer.Stop();
        m_timer.Tick -= QueueRefresh;
        m_preview?.Dispose();
        DetachGraph();
    }

    internal static T? Resolve<T>(string? token)
        where T : AssetObject
            => token?.Split('/') is ["asset", var identity, _] && Guid.TryParse(identity, out Guid id)
               && Assets.TryLoad(id, out T? asset) && asset is { isMissing: false } ? asset : null;

    private void QueueRefresh(
        object? sender,
        EventArgs args
    ) {
        if (!m_queued)
        {
            m_queued = true;
            m_submit(() =>
            {
                m_queued = false;
                if (!m_disposed)
                {
                    Try(() =>
                    {
                        if (Environment.TickCount64 >= m_nextDocumentPoll)
                        {
                            Refresh();
                            m_nextDocumentPoll = Environment.TickCount64 + 160;
                        }
                        m_updateGraphPlayback?.Invoke();
                    });
                }
            });
        }
    }

    private void Refresh()
    {
        if (m_document is { } opened
            && !m_context.documents.documents.Any(document => document.documentID == opened.documentID)
        ) {
            m_document = null;
            m_preview?.Dispose();
            m_preview = null;
            DetachGraph();
            m_body.Content = null;
        }
        EditorSelectionSnapshot snapshot = m_context.queries.GetSelection();
        if (m_selectionVersion != snapshot.version)
        {
            m_selectionVersion = snapshot.version;
            List<object> selected = [];
            snapshot.CopyTargets(m_context, selected);
            object? target = selected.LastOrDefault();
            AssetObject? asset = SelectionAsset(target);
            AssetPath path = target is AssetFileEntry file ? file.assetPath : asset?.assetPath ?? default;
            if (asset is { isMissing: false } && path.source == AssetSourceID.project
                && !string.IsNullOrWhiteSpace(path.localPath) && m_document?.assetID != asset.identity.persistentID
            ) {
                m_document = m_context.documents.Open(path.ToString(), asset.identity.persistentID);
                m_revision = null;
                m_playhead = 0;
                m_selectedKey = Guid.Empty;
                m_state = Guid.Empty;
                m_clipID = Guid.Empty;
                m_treeID = Guid.Empty;
                m_view = 0;
                DetachGraph();
                m_graph = null;
                m_status.Text = null;
            }
        }

        if (m_document is not { isProviderAvailable: true } document)
        {
            return;
        }
        string diagnostic = AnimationDocuments.Diagnostic(document);
        if (diagnostic.Length != 0)
        {
            m_status.Text = diagnostic;
        }
        m_title.Text = document.title + (document.isDirty ? " *" : string.Empty);
        string draft = AnimationDocuments.Revision(document);
        if (m_revision == draft)
        {
            return;
        }
        m_preview?.Dispose();
        m_preview = null;
        DetachGraph();
        m_body.Content = AnimationDocuments.IsUnified(document)
                         ? Unified(document, AnimationDocuments.Read<SpriteAnimatorController2D>(document))
                         : m_sprite is not null
                           ? ScrollBody(Timeline(document, AnimationDocuments.Read<SpriteClip2D>(document)))
                           : Controller(document, AnimationDocuments.Read<SpriteAnimatorController2D>(document));
        m_revision = draft;
    }

    private AssetObject? SelectionAsset(object? selected)
    {
        if (m_sprite is not null)
        {
            return selected switch
            {
                SpriteClip2D clip => clip,
                SpriteClipPlayer2D player => player.clip,
                GameObject owner when owner.TryGetComponent<SpriteClipPlayer2D>(out var player) => player?.clip,
                AssetFileEntry file when Assets.TryLoad(file.assetPath, out SpriteClip2D? clip) => clip,
                SpriteAnimatorController2D controller when IsUnifiedPath(controller.assetPath) => controller,
                SpriteAnimator2D animator when animator.controller is { } controller && IsUnifiedPath(controller.assetPath) => controller,
                GameObject owner when owner.TryGetComponent<SpriteAnimator2D>(out var animator)
                                      && animator?.controller is { } controller && IsUnifiedPath(controller.assetPath) => controller,
                AssetFileEntry file when IsUnifiedPath(file.assetPath)
                                         && Assets.TryLoad(file.assetPath, out SpriteAnimatorController2D? controller) => controller,
                _ => null
            };
        }
        SpriteAnimatorController2D? legacy = selected switch
        {
            SpriteAnimatorController2D controller => controller,
            SpriteAnimator2D animator => animator.controller,
            GameObject owner when owner.TryGetComponent<SpriteAnimator2D>(out var animator) => animator?.controller,
            AssetFileEntry file when !IsUnifiedPath(file.assetPath)
                                     && Assets.TryLoad(file.assetPath, out SpriteAnimatorController2D? controller) => controller,
            _ => null
        };
        return legacy is not null && !IsUnifiedPath(legacy.assetPath) ? legacy : null;
    }

    private Control Timeline(
        EditorDocumentContext document,
        SpriteClip2D clip,
        Guid clipID = default
    ) {
        m_preview?.Dispose();
        m_playhead = Math.Clamp(m_playhead, 0, clip.frameCount - 1);
        var preview = new SpriteClipPreview(clip, m_submit, m_playhead);
        m_preview = preview;
        var timeline = new SpriteClipTimeline(clip)
        {
            Height = 61,
            Focusable = true,
            showExposure = m_timelineMode == 1
        };
        AutomationProperties.SetName(timeline, "Sprite frame timeline");
        var mode = new ComboBox { ItemsSource = new[] { "Dopesheet", "Sprite Exposure" }, SelectedIndex = m_timelineMode };
        AutomationProperties.SetName(mode, "Timeline view");
        mode.SelectionChanged += (
            _,
            _
        ) =>
        {
            m_timelineMode = mode.SelectedIndex;
            timeline.showExposure = m_timelineMode == 1;
        };
        NumericUpDown playhead = Number("Frame", m_playhead, 0, clip.frameCount - 1);
        NumericUpDown samples = Number("Sample rate", clip.sampleRate, 1, 240);
        NumericUpDown length = Number("Length (frames)", clip.frameCount, 1, int.MaxValue);
        var loop = new CheckBox { Content = "Loop", IsChecked = clip.loop };
        var settings = new Expander
        {
            Header = "Clip Settings",
            Content = Row(
                FieldLabel("Samples", samples),
                samples,
                FieldLabel("Frames", length),
                length,
                loop,
                Button("Apply", () => EditClip(document, new SpriteClipEdit
                {
                    clipID = clipID,
                    kind = SpriteClipEditKind.Settings,
                    sampleRate = Integer(samples),
                    frameCount = Integer(length),
                    loop = loop.IsChecked == true
                }))
            )
        };
        var track = new TextBlock
        {
            Text = "Sprite Renderer  /  Sprite",
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(8, 0)
        };
        var trackHeader = new TextBlock
        {
            Text = "Tracks",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0)
        };
        var tracks = new Grid { RowDefinitions = new RowDefinitions("25,*") };
        tracks.Children.Add(trackHeader);
        tracks.Children.Add(track);
        Grid.SetRow(track, 1);
        var trackColumn = new Border
        {
            Child = tracks,
            BorderThickness = new Thickness(0, 0, 1, 0),
            MinWidth = 80,
            MaxWidth = 162
        };
        trackColumn[!Border.BackgroundProperty] = new DynamicResourceExtension("EditorPanelBrush");
        trackColumn[!Border.BorderBrushProperty] = new DynamicResourceExtension("EditorDividerBrush");
        var tracksAndRuler = new Grid { ColumnDefinitions = new ColumnDefinitions("1*,3*") };
        tracksAndRuler.Children.Add(trackColumn);
        tracksAndRuler.Children.Add(timeline);
        Grid.SetColumn(timeline, 1);

        string revision = AnimationDocuments.Revision(document);
        Button add = Button("Add Key", AddKey);
        Button delete = Button("Delete Key", DeleteKey);
        ToolTip.SetTip(add, "Add or replace a Sprite key at the current frame (K)");
        ToolTip.SetTip(delete, "Delete the selected key (Delete)");
        void AddKey()
            => EditClip(document, new SpriteClipEdit
            {
                clipID = clipID,
                kind = SpriteClipEditKind.SetKey,
                frame = m_playhead,
                spriteID = m_sprite?.Invoke()?.identity.persistentID ?? Guid.Empty
            });
        void DeleteKey()
        {
            if (m_selectedKey == Guid.Empty)
            {
                return;
            }
            if (!EditClip(document, new SpriteClipEdit
                {
                    clipID = clipID,
                    kind = SpriteClipEditKind.DeleteKey,
                    keyID = m_selectedKey
                })
            ) {
                return;
            }
            m_selectedKey = Guid.Empty;
            Refresh();
        }
        void RunFromTimeline(Action action)
            => m_submit(() =>
            {
                if (IsCurrent(document, revision))
                {
                    Try(action);
                }
            });

        bool updatingPlayhead = false;
        preview.frameChanged += frame =>
        {
            m_playhead = frame;
            updatingPlayhead = true;
            playhead.Value = frame;
            updatingPlayhead = false;
            timeline.Update(frame, m_selectedKey);
        };
        playhead.ValueChanged += (
            _,
            _
        ) =>
        {
            if (!updatingPlayhead)
            {
                preview.Seek(Integer(playhead));
            }
        };
        timeline.scrubbed += preview.Seek;
        if (!clip.keys.Any(key => key.id == m_selectedKey))
        {
            m_selectedKey = Guid.Empty;
        }
        delete.IsEnabled = m_selectedKey != Guid.Empty;
        timeline.deleteRequested += () => RunFromTimeline(DeleteKey);
        timeline.addRequested += () => RunFromTimeline(AddKey);
        timeline.selected += id =>
        {
            m_selectedKey = id;
            delete.IsEnabled = true;
            preview.Seek(clip.keys.First(key => key.id == id).frame);
            timeline.Update(m_playhead, m_selectedKey);
        };
        timeline.moved += (
            id,
            frame
        ) => RunFromTimeline(() =>
        {
            if (clip.keys.Any(key => key.id != id && key.frame == frame))
            {
                m_status.Text = $"Frame {frame} already has a Sprite key.";
                return;
            }
            if (EditClip(document, new SpriteClipEdit
                {
                    clipID = clipID,
                    kind = SpriteClipEditKind.MoveKey,
                    frame = frame,
                    keyID = id
                })
            ) {
                m_selectedKey = id;
                preview.Seek(frame);
                Refresh();
            }
        });
        timeline.Update(m_playhead, m_selectedKey);
        WrapPanel toolbar = Row(preview.transport, mode, FieldLabel("Frame", playhead), playhead, add, delete);
        return new StackPanel
        {
            Spacing = SECTION_SPACING,
            Children = { toolbar, tracksAndRuler, SectionTitle("Preview"), preview, settings }
        };
    }

    private bool IsCurrent(
        EditorDocumentContext document,
        string revision
    ) => !m_disposed && m_document?.documentID == document.documentID && document.isProviderAvailable
         && AnimationDocuments.Revision(document) == revision;

    private bool EditClip(
        EditorDocumentContext document,
        SpriteClipEdit edit
    ) {
        edit.documentID = document.documentID;
        EditorActionRequest request = m_context.actions.CreateRequest(EditSpriteClipAction.ID, edit);
        EditorActionResult result = m_context.actions.Execute(request);
        m_status.Text = result.accepted ? null : result.message;
        return result.accepted;
    }

    private bool EditAnimator(
        EditorDocumentContext document,
        SpriteAnimatorEdit edit
    ) {
        edit.documentID = document.documentID;
        EditorActionRequest request = m_context.actions.CreateRequest(EditSpriteAnimatorAction.ID, edit);
        EditorActionResult result = m_context.actions.Execute(request);
        m_status.Text = result.accepted ? null : result.message;
        return result.accepted;
    }

    private Control Controller(
        EditorDocumentContext document,
        SpriteAnimatorController2D controller
    ) {
        Choice<Guid>[] stateChoices = controller.states.Select(state => new Choice<Guid>(state.id, state.name)).ToArray();
        var states = new ListBox { ItemsSource = stateChoices, MinHeight = 95, MaxHeight = 180 };
        states.SelectedItem = stateChoices.FirstOrDefault(item => item.value == m_state);
        var name = new TextBox { PlaceholderText = "State name", MinWidth = 140 };
        var stateDetails = new TextBlock { Opacity = .75 };
        void StateSelection()
        {
            m_state = (states.SelectedItem as Choice<Guid>)?.value ?? Guid.Empty;
            name.Text = controller.TryGetState(m_state, out SpriteAnimatorState2D state) ? state.name : null;
            stateDetails.Text = m_state == Guid.Empty
                ? "Select a state"
                : $"{(controller.defaultState == m_state ? "Entry · " : string.Empty)}Motion: {Path.GetFileName(state.motion?.assetPath.localPath) ?? "None"}";
        }
        StateSelection();
        states.SelectionChanged += (
            _,
            _
        ) => StateSelection();
        bool Edit(SpriteAnimatorEdit edit) => EditAnimator(document, edit);

        WrapPanel stateTools = Row(
            name,
            Button("Add State", () =>
            {
                if (Edit(new SpriteAnimatorEdit { kind = SpriteAnimatorEditKind.AddState, name = name.Text ?? string.Empty }))
                {
                    m_state = AnimationDocuments.Read<SpriteAnimatorController2D>(document).states[^1].id;
                }
            }),
            Button("Rename", () => Edit(new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.RenameState,
                stateID = m_state,
                name = name.Text ?? string.Empty
            })),
            Button("Default State", () => Edit(new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.SetDefaultState,
                stateID = m_state
            })),
            Button("Assign Motion", () => Edit(new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.AssignMotion,
                stateID = m_state,
                motionID = m_motion?.Invoke()?.identity.persistentID ?? Guid.Empty
            }))
        );
        var parameterName = new TextBox { PlaceholderText = "Boolean parameter name", MinWidth = 175 };
        var parameterDefault = new CheckBox { Content = "Default true" };
        WrapPanel parameterTools = Row(
            parameterName,
            parameterDefault,
            Button("Add Bool", () => Edit(new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.AddBoolean,
                name = parameterName.Text ?? string.Empty,
                value = parameterDefault.IsChecked == true
            }))
        );
        var from = new ComboBox
        {
            ItemsSource = stateChoices.Prepend(new Choice<Guid>(Guid.Empty, "Any State")).ToArray(),
            SelectedIndex = 0
        };
        var to = new ComboBox { ItemsSource = stateChoices, PlaceholderText = "Destination" };
        var condition = new ComboBox
        {
            ItemsSource = controller.parameters.Select(parameter => new Choice<Guid>(parameter.id, parameter.name))
                .Prepend(new Choice<Guid>(Guid.Empty, "No condition"))
                .ToArray(),
            SelectedIndex = 0
        };
        var expected = new CheckBox { Content = "Is true", IsChecked = true };
        var exit = new CheckBox { Content = "Has Exit Time" };
        NumericUpDown exitTime = Number("Exit Time", 1, 0, 100);
        var transitions = new ListBox
        {
            ItemsSource = controller.transitions.Select(transition => new Choice<Guid>(
                transition.id,
                $"{StateName(transition.from)} → {StateName(transition.to)}"
            )).ToArray(),
            MinHeight = 86,
            MaxHeight = 160
        };
        string StateName(Guid id)
            => id == Guid.Empty
               ? "Any State"
               : controller.TryGetState(id, out SpriteAnimatorState2D state) ? state.name : "(missing)";
        WrapPanel transitionTools = Row(
            from,
            to,
            condition,
            expected,
            exit,
            exitTime,
            Button("Add Transition", () => Edit(new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.AddTransition,
                stateID = (from.SelectedItem as Choice<Guid>)?.value ?? Guid.Empty,
                destinationID = (to.SelectedItem as Choice<Guid>)?.value ?? Guid.Empty,
                parameterID = (condition.SelectedItem as Choice<Guid>)?.value ?? Guid.Empty,
                value = expected.IsChecked == true,
                hasExitTime = exit.IsChecked == true,
                exitTime = (float)(exitTime.Value ?? 0)
            })),
            Button("Delete Selected", () => Edit(new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.DeleteTransition,
                transitionID = (transitions.SelectedItem as Choice<Guid>)?.value ?? Guid.Empty
            }))
        );
        var body = new StackPanel { Spacing = 8 };
        body.Children.AddRange([
            new TextBlock { Text = "States" },
            states,
            stateDetails,
            stateTools,
            new TextBlock { Text = "Parameters" },
            parameterTools,
            new TextBlock { Text = "Transitions" },
            transitions,
            transitionTools
        ]);
        return body;
    }

    private Button Button(
        string label,
        Action action
    ) {
        var button = new Button { Content = label };
        button.Click += (
            _,
            _
        ) => m_submit(() => Try(action));
        return button;
    }

    private void Save()
    {
        if (m_document is { } document)
        {
            m_status.Text = m_context.documents.Save(document.documentID)
                            ? "Saved."
                            : "Could not save. The draft was kept.";
            Refresh();
        }
    }

    private void Revert()
    {
        if (m_document is { } document)
        {
            m_status.Text = m_context.documents.Revert(document.documentID) ? "Reloaded source." : "Could not reload the source.";
            Refresh();
        }
    }

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or IOException)
        {
            m_status.Text = error.Message;
        }
    }

    private static bool IsUnifiedPath(AssetPath path)
        => string.Equals(Path.GetExtension(path.localPath), AnimationDocuments.EXTENSION, StringComparison.OrdinalIgnoreCase);

    private static WrapPanel Row(params Control[] children)
    {
        var row = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        foreach (Control child in children)
        {
            row.Children.Add(child);
        }
        return row;
    }

    private static ScrollViewer ScrollBody(Control child)
        => new()
    {
        Content = child,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private static NumericUpDown Number(
        string label,
        int value,
        int min,
        int max
    ) => new() { PlaceholderText = label, Minimum = min, Maximum = max, Value = value, FormatString = "0", MinWidth = 80 };

    private static int Integer(NumericUpDown number) => decimal.ToInt32(number.Value ?? number.Minimum);

    private static TextBlock FieldLabel(
        string label,
        Control control
    ) {
        AutomationProperties.SetName(control, label);
        return new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
    }

    private sealed record Choice<T>(
        T value,
        string label
    ) {
        public override string ToString() => label;
    }
}
