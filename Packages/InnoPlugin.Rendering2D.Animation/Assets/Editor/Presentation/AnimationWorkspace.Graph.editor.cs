using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.PlayMode;
using InnoEditor.Scene;
using InnoEngine.Graphs;
using InnoEngine.Scene;
using Inno.Plugin.Rendering2D.Sprites;

using DockEdge = Avalonia.Controls.Dock;

namespace Inno.Plugin.Rendering2D.Animation;

internal sealed partial class AnimationWorkspace
{
    private static readonly Guid ANY_STATE = new("FFFFFFFE-166D-48B1-B6E8-6844E4582672");
    private AvaloniaStateGraph? m_graph;
    private Border? m_graphHost;
    private Action? m_unbindGraph;
    private Action? m_updateGraphPlayback;

    private Control Unified(
        EditorDocumentContext document,
        SpriteAnimatorController2D controller
    ) {
        string revision = AnimationDocuments.Revision(document);
        var mode = new TabStrip
        {
            ItemsSource = new[] { "State Machine", "Clip Timeline", "Blend Trees" },
            SelectedIndex = m_view
        };
        AutomationProperties.SetName(mode, "Animation workspace view");
        mode.SelectionChanged += (
            _,
            _
        ) =>
        {
            int selected = mode.SelectedIndex;
            if (selected >= 0 && m_view != selected)
            {
                SubmitNavigation(document, revision, () =>
                {
                    m_view = selected;
                    m_revision = null;
                    Refresh();
                });
            }
        };
        Control body = m_view switch
        {
            1 => EmbeddedClips(document, controller),
            2 => BlendTrees(document, controller),
            _ => StateMachine(document, controller)
        };
        var layout = new DockPanel();
        mode.Margin = new Thickness(0, 0, 0, SECTION_SPACING);
        DockPanel.SetDock(mode, DockEdge.Top);
        layout.Children.Add(mode);
        layout.Children.Add(m_view == 0 ? body : ScrollBody(body));
        return layout;
    }

    private Control EmbeddedClips(
        EditorDocumentContext document,
        SpriteAnimatorController2D controller
    ) {
        SpriteAnimationClip2D? clip = controller.clips.FirstOrDefault(item => item.id == m_clipID)
                                      ?? controller.clips.FirstOrDefault();
        m_clipID = clip?.id ?? Guid.Empty;
        ComboBox clips = Picker("Clip", controller.clips.Select(item => new Choice<Guid>(item.id, item.name)), m_clipID);
        var name = new TextBox { PlaceholderText = "Clip name", MinWidth = 110 };
        string revision = AnimationDocuments.Revision(document);
        clips.SelectionChanged += (
            _,
            _
        ) =>
        {
            if (Picked(clips) is Guid id && id != m_clipID)
            {
                SubmitNavigation(document, revision, () => OpenClip(id));
            }
        };
        Button addClip = Button("Add Clip", () =>
        {
            if (SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                {
                    kind = SpriteAnimatorEditKind.AddClip,
                    name = name.Text ?? string.Empty
                })
            ) {
                OpenClip(AnimationDocuments.Read<SpriteAnimatorController2D>(document).clips[^1].id);
            }
        });
        WrapPanel clipCommands = Row(addClip);
        WrapPanel tools = Row(
            clips,
            new Button
            {
                Content = "Manage Clips",
                Flyout = new Flyout
                {
                    Content = new StackPanel { Spacing = SECTION_SPACING, Children = { name, clipCommands } }
                }
            }
        );
        if (clip is null)
        {
            return new StackPanel { Spacing = 8, Children = { tools, Hint("Add a clip to start keyframing.") } };
        }
        clipCommands.Children.Add(
            Button("Rename", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.RenameClip,
                motionID = clip.id,
                name = name.Text ?? string.Empty
            }))
        );
        clipCommands.Children.Add(
            Button("Delete", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
            {
                kind = SpriteAnimatorEditKind.DeleteClip,
                motionID = clip.id
            }))
        );
        return new StackPanel { Spacing = 8, Children = { tools, Timeline(document, clip.ToPreviewClip(), clip.id) } };
    }

    private void OpenClip(Guid id)
    {
        m_clipID = id;
        m_view = 1;
        m_playhead = 0;
        m_selectedKey = Guid.Empty;
        m_revision = null;
        Refresh();
    }

    private void SubmitNavigation(
        EditorDocumentContext document,
        string revision,
        Action navigate
    ) => m_submit(() => Try(() =>
    {
        if (IsCurrent(document, revision))
        {
            navigate();
        }
    }));

    private Control StateMachine(
        EditorDocumentContext document,
        SpriteAnimatorController2D controller
    ) {
        string revision = AnimationDocuments.Revision(document);
        bool firstMount = m_graph is null;
        AvaloniaStateGraph graph = m_graph ??= new();
        Control canvas = graph.GetView<Control>();
        if (firstMount)
        {
            // The first arrange can still use the provisional stacked layout.
            canvas.Loaded += FrameFirstView;
        }
        canvas.MinHeight = 340;
        graph.canEdit = true;
        AutomationProperties.SetName(canvas, "Animation state machine");
        List<AvaloniaStateGraphNode> nodes = controller.states.Select(state => new AvaloniaStateGraphNode(
            state.id,
            state.name,
            new GraphPosition(state.x, state.y),
            state.id == controller.defaultState
        )).ToList();
        float entryX = nodes.Count == 0 ? 0 : nodes.Min(node => node.position.x);
        float entryY = nodes.Count == 0 ? 0 : nodes.Min(node => node.position.y) - 112;
        nodes.Add(new AvaloniaStateGraphNode(ANY_STATE, "Any State", new GraphPosition(entryX, entryY)));
        graph.Present(
            nodes,
            controller.transitions.Select(transition => new AvaloniaStateGraphEdge(
                transition.id,
                transition.from == Guid.Empty ? ANY_STATE : transition.from,
                transition.to
            )).ToArray()
        );
        m_graphHost = new Border { Child = canvas, ClipToBounds = true };
        m_graphHost[!Border.BackgroundProperty] = new DynamicResourceExtension("EditorCanvasBrush");

        var detail = new ContentControl();
        void ShowSelection()
        {
            if (controller.transitions.FirstOrDefault(edge => edge.id == graph.selectedEdge) is { id: var edgeID } edge
                && edgeID != Guid.Empty
            ) {
                detail.Content = TransitionDetails(document, revision, controller, edge);
            }
            else if (graph.selectedNodes is [var node] && controller.TryGetState(node, out SpriteAnimatorState2D state))
            {
                detail.Content = StateDetails(document, revision, controller, state);
            }
            else
            {
                detail.Content = Hint("Select a state or transition.");
            }
        }
        bool MoveNodes(IReadOnlyDictionary<Guid, GraphPosition> moved)
        {
            SpriteAnimatorStatePositionEdit[] positions = moved
                .Where(item => item.Key != ANY_STATE)
                .Select(item => new SpriteAnimatorStatePositionEdit
                {
                    stateID = item.Key,
                    x = item.Value.x,
                    y = item.Value.y
                })
                .ToArray();
            if (positions.Length == 0)
            {
                return false;
            }
            m_submit(() =>
            {
                bool accepted = false;
                Try(() => accepted = SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                {
                    kind = SpriteAnimatorEditKind.MoveStates,
                    positions = positions
                }));
                if (!accepted)
                {
                    graph.RejectMove();
                }
            });
            return true;
        }
        void Connect(
            Guid source,
            Guid destination
        ) => m_submit(() => AddTransition(source, destination));

        void AddTransition(
            Guid source,
            Guid destination
        ) {
            if (destination != Guid.Empty && destination != ANY_STATE && source != destination)
            {
                SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                {
                    kind = SpriteAnimatorEditKind.AddTransition,
                    stateID = source == ANY_STATE ? Guid.Empty : source,
                    destinationID = destination,
                    hasExitTime = source != ANY_STATE && source != Guid.Empty,
                    exitTime = 1f,
                    durationSeconds = 0.2f
                });
            }
        }

        void OpenNode(Guid node)
            => m_submit(() => Try(() =>
            {
                if (IsCurrent(document, revision) && controller.TryGetState(node, out SpriteAnimatorState2D state))
                {
                    if (controller.TryGetClip(state.motionID, out _))
                    {
                        OpenClip(state.motionID);
                    }
                    else if (controller.FindBlendTree(state.motionID) is not null)
                    {
                        m_treeID = state.motionID;
                        m_view = 2;
                        m_revision = null;
                        Refresh();
                    }
                }
            }));
        graph.selectionChanged += ShowSelection;
        graph.moveNodes = MoveNodes;
        graph.transitionRequested += Connect;
        graph.nodeOpened += OpenNode;
        ShowSelection();
        Control preview = GraphPreview(
            document,
            controller,
            graph,
            out Control parameterValues,
            out Action disposePreview
        );
        m_unbindGraph = () =>
        {
            graph.selectionChanged -= ShowSelection;
            graph.moveNodes = null;
            graph.transitionRequested -= Connect;
            graph.nodeOpened -= OpenNode;
            disposePreview();
        };
        var name = new TextBox { PlaceholderText = "State name", MinWidth = 140 };
        Button create = Button("Create State", () =>
        {
            if (SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                {
                    kind = SpriteAnimatorEditKind.AddState,
                    name = name.Text ?? string.Empty,
                    x = controller.states.Length == 0 ? 0 : controller.states.Max(state => state.x) + 300,
                    y = 0
                })
            ) {
                graph.SelectState(AnimationDocuments.Read<SpriteAnimatorController2D>(document).states[^1].id);
                ShowSelection();
            }
        });
        WrapPanel graphToolbar = Row(
            new Button
            {
                Content = "Add State",
                Flyout = new Flyout
                {
                    Content = new StackPanel { Spacing = SECTION_SPACING, Children = { name, create } }
                }
            },
            Button("Frame All", graph.FrameAll)
        );
        ToolTip.SetTip(canvas, "Drag from a state's output socket to another state's input to create a transition.");
        var graphPane = new DockPanel();
        graphToolbar.Margin = new Thickness(0, 0, 0, SECTION_SPACING);
        DockPanel.SetDock(graphToolbar, DockEdge.Top);
        graphPane.Children.Add(graphToolbar);
        graphPane.Children.Add(m_graphHost);

        ScrollViewer parameters = ScrollBody(ParameterEditor(document, revision, parameterValues));
        var inspectorContent = new StackPanel { Spacing = SECTION_SPACING };
        inspectorContent.Children.AddRange([SectionTitle("Properties"), detail, SectionTitle("Preview"), preview]);
        ScrollViewer inspector = ScrollBody(inspectorContent);
        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,0,0"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            Children = { graphPane, parameters, inspector }
        };
        ScrollViewer viewport = ScrollBody(content);
        ArrangePanes(default);
        viewport.SizeChanged += (
            _,
            args
        ) => ArrangePanes(args.NewSize);
        return viewport;

        void FrameFirstView(
            object? sender,
            RoutedEventArgs args
        ) {
            canvas.Loaded -= FrameFirstView;
            graph.FrameAll();
        }

        void ArrangePanes(Size size)
        {
            bool showSidePanes = size.Width >= 730 && size.Height >= 390;
            content.ColumnDefinitions[0].Width = showSidePanes ? new GridLength(160) : GridLength.Star;
            content.ColumnDefinitions[1].Width = showSidePanes ? GridLength.Star : new GridLength(0);
            content.ColumnDefinitions[2].Width = new GridLength(showSidePanes ? 240 : 0);
            content.RowDefinitions[0].Height = showSidePanes ? GridLength.Star : GridLength.Auto;
            Grid.SetColumn(graphPane, showSidePanes ? 1 : 0);
            Grid.SetRow(parameters, showSidePanes ? 0 : 2);
            Grid.SetColumn(inspector, showSidePanes ? 2 : 0);
            Grid.SetRow(inspector, showSidePanes ? 0 : 1);
            var stackedSpacing = new Thickness(0, SECTION_SPACING, 0, 0);
            parameters.Margin = showSidePanes ? new Thickness(0, 0, SECTION_SPACING, 0) : stackedSpacing;
            inspector.Margin = showSidePanes ? new Thickness(SECTION_SPACING, 0, 0, 0) : stackedSpacing;
            viewport.VerticalScrollBarVisibility = showSidePanes ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            ScrollBarVisibility sideScroll = showSidePanes ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            inspector.VerticalScrollBarVisibility = sideScroll;
            parameters.VerticalScrollBarVisibility = sideScroll;
        }
    }

    private Control StateDetails(
        EditorDocumentContext document,
        string revision,
        SpriteAnimatorController2D controller,
        SpriteAnimatorState2D state
    ) {
        var name = new TextBox { Text = state.name, MinWidth = 100 };
        ComboBox motion = Picker(
            "Motion",
            controller.clips.Select(clip => new Choice<Guid>(clip.id, clip.name))
                .Concat(controller.blendTrees.Select(tree => new Choice<Guid>(tree.id, $"{tree.name} · Blend Tree")))
                .Prepend(new Choice<Guid>(Guid.Empty, "No motion")),
            state.motionID
        );
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Hint(state.id == controller.defaultState ? "State · Entry" : "State"),
                Row(
                    name,
                    Button("Rename", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                    {
                        kind = SpriteAnimatorEditKind.RenameState,
                        stateID = state.id,
                        name = name.Text ?? string.Empty
                    }))
                ),
                Row(
                    motion,
                    Button("Assign", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                    {
                        kind = SpriteAnimatorEditKind.AssignMotion,
                        stateID = state.id,
                        motionID = Picked(motion) ?? Guid.Empty
                    }))
                ),
                Row(
                    Button("Set Entry", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                    {
                        kind = SpriteAnimatorEditKind.SetDefaultState,
                        stateID = state.id
                    })),
                    Button("Delete State", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                    {
                        kind = SpriteAnimatorEditKind.DeleteState,
                        stateID = state.id
                    }))
                )
            }
        };
    }

    private Control TransitionDetails(
        EditorDocumentContext document,
        string revision,
        SpriteAnimatorController2D controller,
        SpriteAnimatorTransition2D edge
    ) {
        string source = controller.TryGetState(edge.from, out SpriteAnimatorState2D from) ? from.name : "Any State";
        string destination = controller.TryGetState(edge.to, out SpriteAnimatorState2D to) ? to.name : "(missing)";
        var exit = new CheckBox { Content = "Has exit time", IsChecked = edge.hasExitTime };
        NumericUpDown exitTime = DecimalField(edge.exitTime);
        NumericUpDown duration = DecimalField(edge.durationSeconds);
        var conditions = new StackPanel { Spacing = 4 };
        var edits = new Dictionary<Guid, ComboBox>();
        foreach (SpriteAnimatorParameter2D parameter in controller.parameters.Where(item => !item.isFloat))
        {
            SpriteAnimatorCondition2D condition = (edge.conditions ?? []).FirstOrDefault(item => item.parameter == parameter.id);
            var values = new ComboBox
            {
                ItemsSource = new[] { "Ignore", "True", "False" },
                SelectedIndex = condition.parameter == Guid.Empty ? 0 : condition.value ? 1 : 2
            };
            edits[parameter.id] = values;
            conditions.Children.Add(Row(FieldLabel(parameter.name, values), values));
        }
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Hint($"{source} → {destination}"),
                Row(exit, FieldLabel("Exit (normalized)", exitTime), exitTime),
                Row(FieldLabel("Duration (s)", duration), duration),
                conditions,
                Row(
                    Button("Apply", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                    {
                        kind = SpriteAnimatorEditKind.EditTransition,
                        transitionID = edge.id,
                        hasExitTime = exit.IsChecked == true,
                        exitTime = (float)(exitTime.Value ?? 0),
                        durationSeconds = (float)(duration.Value ?? 0),
                        conditions = edits.Where(item => item.Value.SelectedIndex is 1 or 2)
                            .Select(item => new SpriteAnimatorCondition2D
                            {
                                parameter = item.Key,
                                value = item.Value.SelectedIndex == 1
                            })
                            .ToArray()
                    })),
                    Button("Delete Link", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                    {
                        kind = SpriteAnimatorEditKind.DeleteTransition,
                        transitionID = edge.id
                    }))
                )
            }
        };
    }

    private Control GraphPreview(
        EditorDocumentContext document,
        SpriteAnimatorController2D controller,
        AvaloniaStateGraph graph,
        out Control parameterValues,
        out Action dispose
    ) {
        var preview = new SpriteAnimatorPlayback2D(controller);
        var image = new SpriteClipPreview.SpriteImage { Height = 96 };
        var surface = new Border { Child = image, ClipToBounds = true };
        surface[!Border.BackgroundProperty] = new DynamicResourceExtension("EditorCanvasBrush");
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
        AutomationProperties.SetName(image, "Animation state-machine preview");
        TextBlock status = Hint("Preview stopped");
        bool running = false;
        long previous = 0;
        Button play = Button("Play Preview", () => running = !running);
        Guid audition = Guid.Empty;
        List<Action> restoreParameterValues = [];
        Button reset = Button("Reset", () =>
        {
            running = false;
            previous = 0;
            audition = Guid.Empty;
            preview = new SpriteAnimatorPlayback2D(controller);
            foreach (Action restore in restoreParameterValues)
            {
                restore();
            }
        });
        Button playLink = Button("Preview Link", () =>
        {
            SpriteAnimatorTransition2D edge = controller.transitions.FirstOrDefault(item => item.id == graph.selectedEdge);
            Guid start = edge.from != Guid.Empty
                         ? edge.from
                         : controller.defaultState != edge.to
                           ? controller.defaultState
                           : controller.states.FirstOrDefault(item => item.id != edge.to).id;
            if (edge.id == Guid.Empty || start == Guid.Empty)
            {
                return;
            }
            preview = new SpriteAnimatorPlayback2D(new SpriteAnimatorController2D
            {
                defaultState = start,
                states = controller.states,
                clips = controller.clips,
                blendTrees = controller.blendTrees,
                transitions = [edge],
                parameters = controller.parameters
            });
            foreach (SpriteAnimatorCondition2D condition in edge.conditions ?? [])
            {
                preview.SetBool(condition.parameter, condition.value);
            }
            audition = edge.id;
            previous = 0;
            running = true;
        });
        SpriteAsset? lastSprite = null;
        var settings = new StackPanel { Spacing = SECTION_SPACING };
        parameterValues = settings;
        if (controller.parameters.Length == 0)
        {
            settings.Children.Add(Hint("No parameters"));
        }
        foreach (SpriteAnimatorParameter2D parameter in controller.parameters)
        {
            Control input;
            if (parameter.isFloat)
            {
                NumericUpDown value = DecimalField(parameter.defaultFloat, -100_000);
                value.Width = 76;
                value.ShowButtonSpinner = false;
                value.ValueChanged += (
                    _,
                    _
                ) => preview.SetFloat(parameter.id, (float)(value.Value ?? 0));
                restoreParameterValues.Add(() => value.Value = (decimal)parameter.defaultFloat);
                input = value;
            }
            else
            {
                var value = new CheckBox { IsChecked = parameter.defaultValue };
                value.IsCheckedChanged += (
                    _,
                    _
                ) => preview.SetBool(parameter.id, value.IsChecked == true);
                restoreParameterValues.Add(() => value.IsChecked = parameter.defaultValue);
                input = value;
            }
            AutomationProperties.SetName(input, parameter.name);
            var label = new TextBlock
            {
                Text = parameter.name,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            ToolTip.SetTip(label, parameter.name);
            var row = new DockPanel();
            DockPanel.SetDock(input, DockEdge.Right);
            row.Children.Add(input);
            row.Children.Add(label);
            settings.Children.Add(row);
        }
        m_updateGraphPlayback = () =>
        {
            long now = Environment.TickCount64;
            bool playing = m_context.modules.TryGet(out IEditorPlayMode? playMode) && playMode.isPlaying;
            SpriteAnimatorPlaybackStatus2D playback = default;
            SpriteAsset? sprite = null;
            play.Content = running ? "Pause Preview" : "Play Preview";
            play.IsEnabled = !playing;
            reset.IsEnabled = !playing;
            playLink.IsEnabled = !playing && graph.selectedEdge != Guid.Empty;
            settings.IsEnabled = !playing;
            graph.canEdit = !playing;
            if (playing)
            {
                SpriteAnimator2D? animator = SelectedAnimator();
                if (animator?.controller?.identity.persistentID == document.assetID)
                {
                    playback = animator.playbackStatus;
                    if (animator.gameObject.TryGetComponent(out SpriteRenderer2D? renderer))
                    {
                        sprite = renderer?.sprite;
                    }
                    status.Text = "Play Mode · Tracking selected Animator";
                }
                else
                {
                    status.Text = "Play Mode · Select an Animator using this asset";
                }
            }
            else
            {
                if (running && previous != 0)
                {
                    preview.Advance(Math.Clamp(now - previous, 0, 100) / 1000d);
                }
                playback = preview.status;
                preview.TrySample(out sprite);
                status.Text = audition != Guid.Empty
                              ? running ? "Link preview running" : "Link preview paused"
                              : running ? "Preview running" : "Preview paused";
            }
            if (!ReferenceEquals(lastSprite, sprite))
            {
                lastSprite = sprite;
                if (sprite is { isMissing: false })
                {
                    image.Show(sprite);
                }
                else
                {
                    image.Clear();
                }
            }
            previous = !playing && running ? now : 0;
            graph.SetPlayback(playback.state, playback.destinationState, playback.transition, playback.transitionProgress);
        };
        dispose = image.Dispose;
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Row(play, playLink, reset),
                surface,
                status
            }
        };
    }

    private SpriteAnimator2D? SelectedAnimator()
    {
        List<object> targets = [];
        m_context.queries.GetSelection().CopyTargets(m_context, targets);
        SpriteAnimator2D? animator = targets.LastOrDefault() switch
        {
            SpriteAnimator2D selected => selected,
            GameObject owner when owner.TryGetComponent<SpriteAnimator2D>(out var component) => component,
            _ => null
        };
        return animator is { isDestroyed: false }
               && m_context.modules.TryGet(out IEditorSceneWorkspace? workspace)
               && !workspace.canPersist && workspace.scenes.Contains(animator.gameObject.scene)
               ? animator
               : null;
    }

    private void DetachGraph()
    {
        m_unbindGraph?.Invoke();
        m_unbindGraph = null;
        m_updateGraphPlayback = null;
        if (m_graphHost is { } host)
        {
            host.Child = null;
            m_graphHost = null;
        }
    }

    private bool SubmitGraphEdit(
        EditorDocumentContext document,
        string revision,
        SpriteAnimatorEdit edit
    ) => IsCurrent(document, revision) && EditAnimator(document, edit);

    private static TextBlock SectionTitle(string title)
        => new() { Text = title, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };

    private static ComboBox Picker(
        string label,
        IEnumerable<Choice<Guid>> items,
        Guid selected
    ) {
        Choice<Guid>[] choices = items.ToArray();
        var picker = new ComboBox
        {
            ItemsSource = choices,
            SelectedItem = choices.FirstOrDefault(choice => choice.value == selected),
            PlaceholderText = label
        };
        AutomationProperties.SetName(picker, label);
        return picker;
    }

    private static Guid? Picked(ComboBox picker) => (picker.SelectedItem as Choice<Guid>)?.value;

    private static NumericUpDown DecimalField(
        float value,
        decimal minimum = 0
    ) => new()
    {
        MinWidth = 72,
        Minimum = minimum,
        Maximum = 100_000,
        Value = (decimal)Math.Clamp(value, (float)minimum, 100_000),
        Increment = 0.05m,
        FormatString = "0.###"
    };

    private static TextBlock Hint(string value) => new() { Text = value, TextWrapping = TextWrapping.Wrap, Opacity = .8 };
}
