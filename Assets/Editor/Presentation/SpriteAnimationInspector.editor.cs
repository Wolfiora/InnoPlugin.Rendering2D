using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents editable clips and a local playback preview without emitting gameplay events.
/// </summary>
/// <param name="previews">
/// Editor-owned offscreen renderer.
/// </param>
/// <param name="controls">
/// Factory for the active presentation's preview surfaces.
/// </param>
[EditorInspector(typeof(SpriteAnimation2DAsset))]
public sealed class SpriteAnimationInspector(
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : Rendering2DDocumentInspector<SpriteAnimation2DAsset>
{
    /// <inheritdoc/>
    protected override Control CreateView(
        Rendering2DDocumentView<SpriteAnimation2DAsset> document,
        SpriteAnimation2DAsset value,
        Action<Action> submit
    ) => Create(document, value, submit, previews, controls);

    internal static Control Create(
        Rendering2DDocumentView<SpriteAnimation2DAsset> document,
        SpriteAnimation2DAsset value,
        Action<Action> submit,
        IEditorPreviewService previews,
        AvaloniaPreviewControls controls
    ) {
        var root = new StackPanel { Spacing = 8 };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        string? clipID = value.clips.FirstOrDefault().id;
        int frame = 0;
        float time = 0;
        bool playing = false;
        bool adjacent = false;
        root.AttachedToVisualTree += (_, _) => timer.Start();
        root.DetachedFromVisualTree += (_, _) => timer.Stop();
        timer.Tick += (_, _) =>
        {
            if (!playing || !TryClip(out SpriteAnimationClip2D clip) || clip.frames.Length == 0)
                return;
            float length = SpriteAnimationEditing2D.Duration(clip.frames);
            time += (float)timer.Interval.TotalSeconds;
            if (time >= length)
            {
                time = clip.loop ? time % length : length;
                playing = clip.loop;
            }
        };
        Rebuild();
        return root;

        bool TryClip(out SpriteAnimationClip2D clip)
        {
            clip = value.clips.FirstOrDefault(item => item.id == clipID);
            return clip.id is not null;
        }

        void Rebuild()
        {
            root.Children.Clear();
            var layout = new Rendering2DDocumentFields<SpriteAnimation2DAsset>(document, submit);
            root.Children.Add(layout.fields);
            layout.Section("Clips");
            var clips = new ComboBox
            {
                ItemsSource = value.clips.Select(clip => string.IsNullOrWhiteSpace(clip.name) ? "Unnamed Clip" : clip.name).ToArray(),
                SelectedIndex = Array.FindIndex(value.clips, clip => clip.id == clipID)
            };
            clips.SelectionChanged += (_, _) =>
            {
                int index = clips.SelectedIndex;
                if (index < 0 || index >= value.clips.Length)
                    return;
                clipID = value.clips[index].id;
                frame = 0;
                time = 0;
                Rebuild();
            };
            layout.Row("Clip", clips);
            var clipActions = new WrapPanel { ItemSpacing = 4, LineSpacing = 4 };
            layout.Add(clipActions);
            clipActions.Children.Add(layout.CreateButton("Add Clip", () =>
            {
                string newID = Guid.NewGuid().ToString("N");
                clipID = newID;
                frame = 0;
                Change("Add Clip", asset => asset.clips =
                    [..asset.clips, new SpriteAnimationClip2D { id = newID, name = "New Clip", loop = true, frames = [] }]);
            }));
            if (!TryClip(out SpriteAnimationClip2D clip))
                return;

            layout.Text("Name", clip.name, (asset, next) => EditClip(asset, current => current with { name = next }));
            layout.Toggle("Loop", clip.loop, (asset, next) => EditClip(asset, current => current with { loop = next }));
            clipActions.Children.Add(layout.CreateButton("Delete Clip", () => Change("Delete Clip", asset =>
            {
                asset.clips = asset.clips.Where(item => item.id != clipID).ToArray();
                clipID = asset.clips.FirstOrDefault().id;
                frame = 0;
            })));
            layout.Section("Timeline");
            var playback = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 4, LineSpacing = 4 };
            layout.Add(playback);
            PlaybackButton("Play / Pause", () => playing = !playing);
            PlaybackButton("Stop", () => { playing = false; time = 0; });
            PlaybackButton("Previous", () => SelectFrame(frame - 1));
            PlaybackButton("Next", () => SelectFrame(frame + 1));
            PlaybackButton("Adjacent Frames", () => { adjacent = !adjacent; Rebuild(); });

            if (document.context.modules.TryGet(out Rendering2DSpritePreviewModule? thumbnails))
            {
                var previewRow = new WrapPanel { ItemSpacing = 4, LineSpacing = 4 };
                layout.Add(previewRow);
                if (adjacent)
                    previewRow.Children.Add(thumbnails.CreateThumbnail(previews, controls, () => SpriteAt(-1), 72));
                previewRow.Children.Add(thumbnails.CreateThumbnail(previews, controls, () => SpriteAt(0), 150));
                if (adjacent)
                    previewRow.Children.Add(thumbnails.CreateThumbnail(previews, controls, () => SpriteAt(1), 72));
            }

            layout.Button("Add Frame", () =>
            {
                frame = clip.frames.Length;
                Change("Add Frame", asset => EditClip(asset, current => current with
                {
                    frames = [..current.frames, new SpriteAnimationFrame2D { duration = 1f / 12f, eventId = "" }]
                }));
            });
            if (clip.frames.Length == 0)
                return;

            frame = Math.Clamp(frame, 0, clip.frames.Length - 1);
            var timeline = new ComboBox
            {
                ItemsSource = clip.frames.Select((item, index) => $"{index + 1} · {item.duration:0.###}s {item.eventId}").ToArray(),
                SelectedIndex = frame
            };
            timeline.SelectionChanged += (_, _) => SelectFrame(timeline.SelectedIndex);
            layout.Row("Frame", timeline);
            int selectedFrame = frame;
            layout.Float("Duration (s)", clip.frames[frame].duration, (asset, next) =>
                EditFrame(asset, selectedFrame, current => current with { duration = next }), 0.004167m, 3600);
            layout.Text("Event", clip.frames[frame].eventId, (asset, next) =>
                EditFrame(asset, selectedFrame, current => current with { eventId = next }));
            layout.Button("Duplicate Frame", () =>
                Change("Duplicate Frame", asset => EditClip(asset, current => current with
                {
                    frames = SpriteAnimationEditing2D.Duplicate(current.frames, selectedFrame)
                })));
            layout.Button("Remove Frame", () =>
                Change("Remove Frame", asset => EditClip(asset, current => current with
                {
                    frames = current.frames.Where((_, index) => index != selectedFrame).ToArray()
                })));
            if (frame > 0)
                layout.Button("Move Left", () => Move(selectedFrame, selectedFrame - 1));
            if (frame + 1 < clip.frames.Length)
                layout.Button("Move Right", () => Move(selectedFrame, selectedFrame + 1));

            void PlaybackButton(
                string label,
                Action activate
            ) {
                var control = new Button { Content = label };
                control.Click += (_, _) => activate();
                playback.Children.Add(control);
            }
        }

        void SelectFrame(int next)
        {
            if (!TryClip(out SpriteAnimationClip2D clip) || clip.frames.Length == 0)
                return;
            frame = Math.Clamp(next, 0, clip.frames.Length - 1);
            time = clip.frames.Take(frame).Sum(item => item.duration);
            playing = false;
            Rebuild();
        }

        SpriteReference2D SpriteAt(int offset)
        {
            if (!TryClip(out SpriteAnimationClip2D clip) || clip.frames.Length == 0)
                return default;
            int active = SpriteAnimationEditing2D.FrameAt(clip.frames, time) + offset;
            return active >= 0 && active < clip.frames.Length ? clip.frames[active].sprite : default;
        }

        void Change(
            string name,
            Action<SpriteAnimation2DAsset> edit
        ) {
            document.Edit(name, edit);
            value = document.Read() ?? value;
            Rebuild();
        }

        void Move(
            int from,
            int to
        ) {
            frame = to;
            Change("Move Frame", asset => EditClip(asset, current => current with
            {
                frames = SpriteAnimationEditing2D.Move(current.frames, from, to)
            }));
        }

        void EditClip(
            SpriteAnimation2DAsset asset,
            Func<SpriteAnimationClip2D, SpriteAnimationClip2D> edit
        ) {
            int index = Array.FindIndex(asset.clips, current => current.id == clipID);
            if (index >= 0)
                asset.clips[index] = edit(asset.clips[index]);
        }

        void EditFrame(
            SpriteAnimation2DAsset asset,
            int index,
            Func<SpriteAnimationFrame2D, SpriteAnimationFrame2D> edit
        ) => EditClip(asset, current =>
        {
            if (index < current.frames.Length)
                current.frames[index] = edit(current.frames[index]);
            return current;
        });
    }
}
