using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using InnoEngine.Scene;
using Inno.Plugin.Rendering2D.Sprites;

namespace Inno.Plugin.Rendering2D.Animation;

internal sealed class AnimationWorkspace : ScrollViewer, IDisposable
{
    private readonly EditorContext m_context;
    private readonly Action<Action> m_submit;
    private readonly Func<SpriteAsset?>? m_sprite;
    private readonly Func<SpriteClip2D?>? m_motion;
    private readonly DispatcherTimer m_timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly TextBlock m_title = new() { FontSize = 16, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock m_status = new() { TextWrapping = TextWrapping.Wrap };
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
        var heading = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children = { m_title, Button("Save", Save), Button("Revert", Revert) }
        };
        Content = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(12),
            Children = { heading, m_body, m_status }
        };
        m_title.Text = sprite is not null ? "Select an Animation Clip" : "Select an Animator Controller";
        m_timer.Tick += QueueRefresh;
        m_timer.Start();
    }

    public void Dispose()
    {
        m_disposed = true;
        m_timer.Stop();
        m_timer.Tick -= QueueRefresh;
        m_preview?.Dispose();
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
                    Try(Refresh);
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
        m_body.Content = m_sprite is not null
                         ? Timeline(document, AnimationDocuments.Read<SpriteClip2D>(document))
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
                _ => null
            };
        }
        return selected switch
        {
            SpriteAnimatorController2D controller => controller,
            SpriteAnimator2D animator => animator.controller,
            GameObject owner when owner.TryGetComponent<SpriteAnimator2D>(out var animator) => animator?.controller,
            AssetFileEntry file when Assets.TryLoad(file.assetPath, out SpriteAnimatorController2D? controller) => controller,
            _ => null
        };
    }

    private Control Timeline(
        EditorDocumentContext document,
        SpriteClip2D clip
    ) {
        m_preview?.Dispose();
        m_playhead = Math.Clamp(m_playhead, 0, clip.frameCount - 1);
        var preview = new SpriteClipPreview(clip, m_submit, m_playhead);
        m_preview = preview;
        var timeline = new SpriteClipTimeline(clip) { Height = 64, showExposure = m_timelineMode == 1 };
        AutomationProperties.SetName(timeline, "Sprite frame timeline");
        var mode = new ComboBox { ItemsSource = new[] { "Dopesheet", "Sprite Exposure" }, SelectedIndex = m_timelineMode };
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
        WrapPanel header = Row(
            FieldLabel("Sample rate", samples),
            samples,
            FieldLabel("Length (frames)", length),
            length,
            loop,
            Button("Apply Clip Settings", () => EditClip(document, new SpriteClipEdit
            {
                kind = SpriteClipEditKind.Settings,
                sampleRate = Integer(samples),
                frameCount = Integer(length),
                loop = loop.IsChecked == true
            }))
        );
        Choice<SpriteKey2D>[] keyChoices = clip.keys.OrderBy(key => key.frame)
            .Select(key => new Choice<SpriteKey2D>(
                key,
                $"{key.frame}    {Path.GetFileName(key.sprite?.assetPath.localPath) ?? "None"}"
            ))
            .ToArray();
        var keys = new ListBox
        {
            MaxHeight = 128,
            ItemsSource = keyChoices,
            SelectedItem = keyChoices.FirstOrDefault(key => key.value.id == m_selectedKey),
            IsVisible = keyChoices.Length > 0
        };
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
        timeline.selected += id =>
        {
            keys.SelectedItem = keyChoices.FirstOrDefault(key => key.value.id == id);
            if (keys.SelectedItem is Choice<SpriteKey2D> key)
            {
                preview.Seek(key.value.frame);
            }
        };
        keys.SelectionChanged += (
            _,
            _
        ) =>
        {
            m_selectedKey = Guid.Empty;
            if (keys.SelectedItem is Choice<SpriteKey2D> key)
            {
                m_selectedKey = key.value.id;
                preview.Seek(key.value.frame);
            }
            timeline.Update(m_playhead, m_selectedKey);
        };
        timeline.Update(m_playhead, m_selectedKey);
        WrapPanel toolbar = Row(
            mode,
            FieldLabel("Frame", playhead),
            playhead,
            Button("Add / Replace Key", () => EditClip(document, new SpriteClipEdit
            {
                kind = SpriteClipEditKind.SetKey,
                frame = Integer(playhead),
                spriteID = m_sprite?.Invoke()?.identity.persistentID ?? Guid.Empty
            })),
            Button("Move Selected", () => EditClip(document, new SpriteClipEdit
            {
                kind = SpriteClipEditKind.MoveKey,
                frame = Integer(playhead),
                keyID = (keys.SelectedItem as Choice<SpriteKey2D>)?.value.id ?? Guid.Empty
            })),
            Button("Delete Selected", () => EditClip(document, new SpriteClipEdit
            {
                kind = SpriteClipEditKind.DeleteKey,
                keyID = (keys.SelectedItem as Choice<SpriteKey2D>)?.value.id ?? Guid.Empty
            }))
        );
        return new StackPanel
        {
            Spacing = 8,
            Children = { header, preview, toolbar, new TextBlock { Text = "Sprite Renderer / Sprite" }, timeline, keys }
        };
    }

    private void EditClip(
        EditorDocumentContext document,
        SpriteClipEdit edit
    ) {
        edit.documentID = document.documentID;
        EditorActionRequest request = m_context.actions.CreateRequest(EditSpriteClipAction.ID, edit);
        EditorActionResult result = m_context.actions.Execute(request);
        m_status.Text = result.accepted ? null : result.message;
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
        bool Edit(SpriteAnimatorEdit edit)
        {
            edit.documentID = document.documentID;
            EditorActionRequest request = m_context.actions.CreateRequest(EditSpriteAnimatorAction.ID, edit);
            EditorActionResult result = m_context.actions.Execute(request);
            m_status.Text = result.accepted ? null : result.message;
            return result.accepted;
        }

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

    private static WrapPanel Row(params Control[] children)
    {
        var row = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        foreach (Control child in children)
        {
            row.Children.Add(child);
        }
        return row;
    }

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
