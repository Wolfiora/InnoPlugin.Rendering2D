using System;
using System.Collections.Generic;
using System.Text.Json;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Input;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Provides orthographic XY navigation and selection in the Scene viewport.
/// </summary>
[EditorSceneMode(ID, "2D")]
public sealed class Scene2DMode : IEditorSceneMode, IEditorSceneModeAffinity
{
    internal const string ID = "inno.rendering2d.core.scene";
    internal static readonly Dictionary<string, Session> sessions = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public int Rate(EditorSceneModeAffinityContext context) => context.Contains<Camera2D>() ? 1 : 0;

    /// <inheritdoc/>
    public IEditorSceneModeSession Open(EditorSceneModeContext context) => new Session(context);

    internal sealed class Session : IEditorSceneModeSession, IEditorViewportCoordinateConverter
    {
        private static readonly Color S_GRID = new(0.29f, 0.34f, 0.4f, 0.52f);
        private static readonly Color S_AXIS = new(0.42f, 0.51f, 0.6f, 0.8f);
        private readonly EditorSceneModeContext m_context;
        private readonly EditorSceneCommand[] m_pivotCommands;
        private readonly EditorSceneCommand[] m_centerCommands;
        private Vector2 m_size;
        private Vector2 m_center;
        private Vector2 m_last;
        private Vector2? m_pick;
        private MouseButton? m_pan;
        private float m_halfHeight = 5f;

        internal Session(EditorSceneModeContext context)
        {
            m_context = context;
            var togglePivot = new EditorActionRequest(
                RectPivotAction.ID,
                "System.Private.CoreLib/System.String",
                JsonSerializer.Serialize(context.viewportID)
            );
            m_pivotCommands = [new EditorSceneCommand("Pivot", togglePivot)];
            m_centerCommands = [new EditorSceneCommand("Center", togglePivot)];
            m_context.coordinates = this;
            sessions.Add(context.viewportID, this);
        }

        internal bool showRect { get; set; }
        internal bool centerResize { get; set; }
        internal bool canProject => m_size.x > 0f && m_size.y > 0f;

        internal View2D GetView(float aspect)
            => OutputRouting2D.CreateView(
                new Vector3(m_center.x, m_center.y, -100f),
                Quaternion.identity,
                m_halfHeight,
                aspect
            );

        public EditorSceneViewPlan DescribeView(EditorSceneViewSample sample)
        {
            m_size = sample.size;
            Vector2? pick = m_pick;
            m_pick = null;
            var lines = new List<EditorSceneOverlayLine>();
            if (canProject)
            {
                AddGrid(lines);
                if (showRect && GetSelection(m_context) is { } selected)
                {
                    RectTool.AddOutline(lines, this, selected);
                }
            }
            return new EditorSceneViewPlan
            {
                outputKind = ID,
                overlay = lines,
                contributorPick = pick,
                commands = !showRect ? [] : centerResize ? m_centerCommands : m_pivotCommands
            };
        }

        public bool RouteTool(EditorSceneInput input) => m_pan is null && (input.modifiers & KeyModifier.Alt) == 0;

        public EditorSceneInputResult HandleInput(EditorSceneInput input)
        {
            if (m_size.y <= 0f)
            {
                return default;
            }
            switch (input.phase)
            {
                case EditorSceneInputPhase.Down when input.changedButton == MouseButton.Middle
                    || input.changedButton == MouseButton.Left && (input.modifiers & KeyModifier.Alt) != 0:
                    m_pan = input.changedButton;
                    m_last = input.position;
                    return new EditorSceneInputResult(true, capture: true, focus: true);
                case EditorSceneInputPhase.Move when m_pan is not null:
                    m_center += ScreenToWorld(m_last) - ScreenToWorld(input.position);
                    m_last = input.position;
                    return new EditorSceneInputResult(true);
                case EditorSceneInputPhase.Up when m_pan is not null && input.changedButton == m_pan:
                    m_pan = null;
                    return new EditorSceneInputResult(true, release: true);
                case EditorSceneInputPhase.Down when input.changedButton == MouseButton.Left:
                    m_pick = input.position;
                    return new EditorSceneInputResult(true, focus: true);
                case EditorSceneInputPhase.Wheel:
                    Vector2 anchor = ScreenToWorld(input.position);
                    m_halfHeight = Math.Clamp(m_halfHeight * MathF.Exp(-input.wheel.y * 0.15f), 0.025f, 10000f);
                    m_center += anchor - ScreenToWorld(input.position);
                    return new EditorSceneInputResult(true);
                case EditorSceneInputPhase.KeyDown when input.key == KeyCode.F && GetSelection(m_context) is { } transform:
                    Vector3 center = transform.worldPosition;
                    m_center = new Vector2(center.x, center.y);
                    m_halfHeight = Math.Max(1f, transform.localScale.Length());
                    return new EditorSceneInputResult(true);
                default:
                    return default;
            }
        }

        public void Cancel(EditorSceneCancelReason reason)
        {
            m_pan = null;
            m_pick = null;
        }

        public void Dispose()
        {
            sessions.Remove(m_context.viewportID);
            m_context.coordinates = null;
        }

        public Vector2 ScreenToWorld(Vector2 screenPosition)
        {
            Vector2 offset = screenPosition - m_size * 0.5f;
            return m_center + new Vector2(offset.x, -offset.y) * (2f * m_halfHeight / m_size.y);
        }

        public Vector2 WorldToScreen(Vector2 worldPosition)
        {
            Vector2 offset = worldPosition - m_center;
            return m_size * 0.5f + new Vector2(offset.x, -offset.y) * (m_size.y / (2f * m_halfHeight));
        }

        private void AddGrid(List<EditorSceneOverlayLine> lines)
        {
            float step = MathF.Pow(10f, MathF.Ceiling(MathF.Log10(40f * m_halfHeight / m_size.y)));
            Vector2 topLeft = ScreenToWorld(Vector2.ZERO);
            Vector2 bottomRight = ScreenToWorld(m_size);
            int firstX = (int)MathF.Ceiling(topLeft.x / step);
            int firstY = (int)MathF.Ceiling(bottomRight.y / step);
            int lastX = (int)MathF.Floor(bottomRight.x / step);
            int lastY = (int)MathF.Floor(topLeft.y / step);
            for (int x = firstX; x <= lastX && x - firstX < 256; x++)
            {
                float pixel = WorldToScreen(new Vector2(x * step, 0)).x;
                lines.Add(new EditorSceneOverlayLine(new Vector2(pixel, 0), new Vector2(pixel, m_size.y), x == 0 ? S_AXIS : S_GRID));
            }
            for (int y = firstY; y <= lastY && y - firstY < 256; y++)
            {
                float pixel = WorldToScreen(new Vector2(0, y * step)).y;
                lines.Add(new EditorSceneOverlayLine(new Vector2(0, pixel), new Vector2(m_size.x, pixel), y == 0 ? S_AXIS : S_GRID));
            }
        }
    }

    internal static Transform? GetSelection(EditorSceneModeContext context)
        => context.selection.selectedTarget switch
    {
        GameObject { isDestroyed: false } owner => owner.transform,
        GameComponent { isDestroyed: false } component => component.transform,
        _ => null
    };
}

[EditorAction(ID, description = "Switches the 2D Rect Tool between anchored and centered resizing.")]
internal sealed class RectPivotAction : EditorArgumentAction<string>
{
    internal const string ID = "rendering-2d/toggle-rect-pivot";

    protected override EditorActionAvailability Query(EditorActionArgumentContext<string> context)
        => Scene2DMode.sessions.TryGetValue(context.argument, out var session) && session.showRect
            ? EditorActionAvailability.available
            : EditorActionAvailability.Unavailable("The Rect Tool is not active.");

    protected override EditorActionResult Execute(EditorActionArgumentContext<string> context)
    {
        Scene2DMode.Session session = Scene2DMode.sessions[context.argument];
        session.centerResize = !session.centerResize;
        return EditorActionResult.Success();
    }
}
