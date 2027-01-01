using System;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class AnimationDraft : Draft
    {
        private SpriteAnimationClip2D[] m_clips = [];
        private int m_selectedClip;
        private int m_selectedFrame;
        private int m_firstFrame;
        private float m_playhead;
        private float m_framesPerSecond = 12f;
        private float m_zoom = 1f;
        private bool m_playing;
        private bool m_adjacentFrames;
        private string m_newName = "Idle";
        private float m_resizeDuration;
        private float m_resizePixelsPerSecond;
        private string? m_gesture;

        protected override AssetObject Build(AssetObject source)
        {
            SpriteAnimation2DAsset asset = (SpriteAnimation2DAsset)source;
            m_clips = CloneClips(asset.clips);
            m_changed = Draw();
            if (TryFrames(out SpriteAnimationFrame2D[] frames))
            {
                m_selectedFrame = Math.Clamp(m_selectedFrame, 0, frames.Length - 1);
                ui.Heading("Frame Sprite");
                ui.Label("Preview playback does not dispatch gameplay events.");
                SpriteReference2D sprite = SelectedFrame().sprite;
                if (m_sprites.Edit(ui, "Sprite", ref sprite))
                {
                    ReplaceFrame(SelectedFrame() with { sprite = sprite });
                    m_changed = true;
                }

                int active = SpriteAnimationEditing2D.FrameAt(frames, m_playhead);
                if (m_adjacentFrames && active > 0)
                {
                    SpritePreview2D.Draw(ui, frames[active - 1].sprite, 72);
                }
                SpritePreview2D.Draw(ui, frames[active].sprite, 150);
                if (m_adjacentFrames && active + 1 < frames.Length)
                {
                    SpritePreview2D.Draw(ui, frames[active + 1].sprite, 72);
                }
                m_previewPlaying = m_playing;
            }

            if (m_changed)
            {
                asset.clips = m_clips;
            }
            return asset;
        }

        protected override void Release() => m_clips = [];

        private bool Draw()
        {
            bool changed = false;
            ui.Heading("Clips");
            ui.Label("Names are editable. Playback identities stay stable.");
            string[] titles = m_clips.Select(clip => string.IsNullOrWhiteSpace(clip.name) ? clip.id : clip.name).ToArray();
            if (ui.Choice("Clip", ref m_selectedClip, titles))
            {
                m_selectedFrame = 0;
                m_playhead = 0;
                m_firstFrame = 0;
            }

            _ = ui.Text("New Clip", ref m_newName);
            if (ui.Button("Add Clip"))
            {
                m_clips =
                [
                    ..m_clips,
                    new SpriteAnimationClip2D
                    {
                        id = Guid.NewGuid().ToString("N"),
                        name = string.IsNullOrWhiteSpace(m_newName) ? "New Clip" : m_newName.Trim(),
                        loop = true,
                        frames = []
                    }
                ];
                m_selectedClip = m_clips.Length - 1;
                m_selectedFrame = 0;
                m_playhead = 0;
                changed = true;
            }

            if (m_clips.Length == 0)
            {
                ui.Label("Add a clip, add frames, choose their sprites, then Save.");
                return changed;
            }

            m_selectedClip = Math.Clamp(m_selectedClip, 0, m_clips.Length - 1);
            SpriteAnimationClip2D clip = m_clips[m_selectedClip];
            ui.Heading("Selected Clip");
            ui.Label("Changing the name preserves the clip identity used by Animator components.");
            string name = clip.name ?? string.Empty;
            bool loop = clip.loop;
            changed |= ui.Text("Name", ref name);
            changed |= ui.Toggle("Loop", ref loop);

            clip.name = name;
            clip.loop = loop;
            m_clips[m_selectedClip] = clip;
            if (ui.Button("Delete Clip"))
            {
                m_clips = m_clips.Where((
                    _,
                    index
                ) => index != m_selectedClip).ToArray();
                m_selectedClip = Math.Max(0, m_selectedClip - 1);
                m_playing = false;
                return true;
            }

            SpriteAnimationFrame2D[] frames = clip.frames ?? [];
            ui.Heading("Timeline");
            ui.Label("Click to select. Drag a frame horizontally to resize its duration.");
            if (ui.Button(m_playing ? "Pause" : "Play"))
            {
                m_playing = !m_playing;
            }
            if (ui.Button("Stop"))
            {
                m_playing = false;
                m_playhead = 0;
            }

            if (ui.Button("Previous") && frames.Length > 0)
            {
                Step(frames, -1);
            }
            if (ui.Button("Next") && frames.Length > 0)
            {
                Step(frames, 1);
            }
            _ = ui.Float("New Frame FPS", ref m_framesPerSecond, 1f, 240f);
            _ = ui.Float("Zoom", ref m_zoom, 0.5f, 8f);
            _ = ui.Toggle("Adjacent Frames", ref m_adjacentFrames);
            float clipDuration = SpriteAnimationEditing2D.Duration(frames);
            if (m_playing && clipDuration > 0f)
            {
                m_playhead += MathF.Max(0f, ui.input.elapsed);
                if (m_playhead >= clipDuration)
                {
                    m_playhead = clip.loop ? m_playhead % clipDuration : clipDuration;
                    m_playing &= clip.loop;
                }
            }

            if (clipDuration > 0f)
            {
                _ = ui.Float("Playhead", ref m_playhead, 0f, clipDuration, slider: true);
            }
            ui.Label($"{m_playhead:0.000} / {clipDuration:0.000} s · {frames.Length} frames");
            changed |= DrawTimeline(frames);

            if (ui.Button("Add Frame"))
            {
                SpriteAnimationFrame2D frame = frames.Length == 0
                                               ? new SpriteAnimationFrame2D()
                                               : frames[Math.Clamp(m_selectedFrame, 0, frames.Length - 1)];
                frame.duration = 1f / m_framesPerSecond;
                frame.eventId = string.Empty;
                clip.frames = [..frames, frame];
                m_clips[m_selectedClip] = clip;
                m_selectedFrame = clip.frames.Length - 1;
                return true;
            }

            if (frames.Length == 0)
            {
                ui.Label("Add a frame to begin. Assign its sprite before saving.");
                return changed;
            }

            m_selectedFrame = Math.Clamp(m_selectedFrame, 0, frames.Length - 1);
            if (ui.Button("Duplicate"))
            {
                clip.frames = SpriteAnimationEditing2D.Duplicate(frames, m_selectedFrame);
                m_selectedFrame++;
                changed = true;
            }

            if (ui.Button("Remove"))
            {
                clip.frames = frames.Where((
                    _,
                    index
                ) => index != m_selectedFrame).ToArray();
                m_selectedFrame = Math.Max(0, m_selectedFrame - 1);
                changed = true;
            }

            if (ui.Button("Move Left") && m_selectedFrame > 0)
            {
                clip.frames = SpriteAnimationEditing2D.Move(frames, m_selectedFrame, m_selectedFrame - 1);
                m_selectedFrame--;
                changed = true;
            }

            if (ui.Button("Move Right") && m_selectedFrame + 1 < frames.Length)
            {
                clip.frames = SpriteAnimationEditing2D.Move(frames, m_selectedFrame, m_selectedFrame + 1);
                m_selectedFrame++;
                changed = true;
            }

            m_clips[m_selectedClip] = clip;
            if (clip.frames is { Length: > 0 })
            {
                m_selectedFrame = Math.Clamp(m_selectedFrame, 0, clip.frames.Length - 1);
                SpriteAnimationFrame2D frame = SelectedFrame();
                float duration = frame.duration;
                string eventID = frame.eventId ?? string.Empty;
                bool edited;
                edited = ui.Float("Duration (s)", ref duration, 1f / 240f, 3600f);
                edited |= ui.Text("Event", ref eventID);

                if (edited)
                {
                    frame.duration = duration;
                    frame.eventId = eventID;
                    ReplaceFrame(frame);
                    changed = true;
                }
            }

            return changed;
        }

        private bool DrawTimeline(SpriteAnimationFrame2D[] frames)
        {
            if (frames.Length == 0)
            {
                return false;
            }
            m_firstFrame = Math.Clamp(m_firstFrame, 0, frames.Length - 1);
            ui.Integer("First Frame", ref m_firstFrame, 0, frames.Length - 1);
            float scale = Math.Clamp(ui.width / MathF.Max(SpriteAnimationEditing2D.Duration(frames), 0.01f) * m_zoom, 24, 1000);
            float cursor = 0;
            float start = frames.Take(m_firstFrame).Sum(frame => frame.duration);
            bool changed = false;
            ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, 46]));
            for (int index = m_firstFrame; index < Math.Min(frames.Length, m_firstFrame + 128); index++)
            {
                float width = Math.Min(ui.width, Math.Max(28, frames[index].duration * scale));
                if (cursor + width > ui.width)
                {
                    break;
                }

                string id = $"timeline/{index}";
                string title = $"{index + 1}" + (string.IsNullOrEmpty(frames[index].eventId) ? string.Empty : " *");
                ui.Add(new AssetEditorItem(id, "button", title, "#EEEEEE", [cursor, 1, width, 42]));
                if (m_selectedFrame == index)
                {
                    ui.Add(new AssetEditorItem(string.Empty, "rect", string.Empty, "#FFA447", [cursor, 1, width, 42]));
                }
                if (m_playhead >= start && m_playhead < start + frames[index].duration)
                {
                    float x = cursor + (m_playhead - start) / frames[index].duration * width;
                    ui.Add(new AssetEditorItem(string.Empty, "line", string.Empty, "#FFCA68", [x, 1, x, 43]));
                }

                if (ui.input.control == id)
                {
                    if (ui.input.value == "press")
                    {
                        m_selectedFrame = index;
                        m_playhead = start;
                        m_resizeDuration = frames[index].duration;
                        m_resizePixelsPerSecond = scale;
                        m_gesture = Guid.NewGuid().ToString("N");
                    }
                    else if (m_gesture is not null && m_selectedFrame == index)
                    {
                        float value = Math.Clamp(m_resizeDuration + ui.input.x / m_resizePixelsPerSecond, 1f / 240f, 3600f);
                        changed = frames[index].duration != value;
                        frames[index].duration = value;
                        m_editGesture = m_gesture;
                        if (ui.input.value == "release")
                        {
                            m_gesture = null;
                        }
                    }
                }

                start += frames[index].duration;
                cursor += width + 2;
            }
            ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
            return changed;
        }

        private bool TryFrames(out SpriteAnimationFrame2D[] frames)
        {
            frames = m_clips.Length > 0 ? m_clips[Math.Clamp(m_selectedClip, 0, m_clips.Length - 1)].frames ?? [] : [];
            return frames.Length > 0;
        }

        private SpriteAnimationFrame2D SelectedFrame() => m_clips[m_selectedClip].frames[m_selectedFrame];

        private void ReplaceFrame(SpriteAnimationFrame2D frame) => m_clips[m_selectedClip].frames[m_selectedFrame] = frame;

        private void Step(
            SpriteAnimationFrame2D[] frames,
            int direction
        ) {
            m_playing = false;
            m_selectedFrame = Math.Clamp(SpriteAnimationEditing2D.FrameAt(frames, m_playhead) + direction, 0, frames.Length - 1);
            m_playhead = frames.Take(m_selectedFrame).Sum(frame => frame.duration);
        }

        private static SpriteAnimationClip2D[] CloneClips(SpriteAnimationClip2D[] source)
            => source.Select(clip => clip with { frames = clip.frames?.ToArray() ?? [] }).ToArray();
    }
}
