using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Mathematics;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Edits Polygon2D fields through the active Inspector sample.
/// </summary>
[EditorPropertyDrawer(typeof(Light2D), nameof(Light2D.shape))]
[EditorPropertyDrawer(typeof(ShadowCaster2D), nameof(ShadowCaster2D.shape))]
public sealed class Polygon2DDrawer : EditorPropertyDrawer
{
    private readonly Dictionary<string, string> m_choices = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public override void Draw(
        InspectorContext ui,
        InspectorProperty property
    ) {
        Vector2[] points = property.Get<Vector2[]>();
        ui.Label("Drag a vertex to edit the selected shape.");
        if (ui.Button("Create Square"))
        {
            property.Set<Vector2[]>([new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)]);
            return;
        }
        if (Edit(ui, "shape", points, false))
        {
            property.Set(points);
        }
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 value = points[i];
            if (ui.Float($"Point {i + 1} X", ref value.x) | ui.Float($"Point {i + 1} Y", ref value.y))
            {
                points[i] = value;
                property.Set(points);
            }
            if (ui.Button($"Remove Point {i + 1}"))
            {
                property.Set<Vector2[]>([.. points.Take(i), .. points.Skip(i + 1)]);
                return;
            }
        }
        if (ui.Button("Add Point"))
        {
            Vector2 point = points.Length > 1 ? (points[^1] + points[0]) * 0.5f : new Vector2(points.Length, 0);
            property.Set<Vector2[]>([.. points, point]);
        }
    }

    internal string? gesture { get; private set; }

    internal bool Edit(
        InspectorContext ui,
        string key,
        Vector2[] points,
        bool normalized,
        Guid image = default,
        Rect crop = default
    ) {
        gesture = null;
        if (points.Length < 2)
        {
            return false;
        }
        float extent = normalized ? 1 : Math.Max(1, points.Max(p => Math.Max(Math.Abs(p.x), Math.Abs(p.y))));
        float side = Math.Max(32, Math.Min(240, ui.width - 20));
        float w = side;
        float h = side;
        if (image != Guid.Empty && crop.width > 0 && crop.height > 0)
        {
            float fit = side / Math.Max(crop.width, crop.height);
            w = crop.width * fit;
            h = crop.height * fit;
        }
        float centerX = ui.width / 2f;
        float centerY = h / 2f + 10;
        bool edited = false;
        string drag = ui.frame.assetID + "/" + key + "/vertex";
        if (ui.input.control.StartsWith(key + "/point/", StringComparison.Ordinal)
            && int.TryParse(ui.input.control.AsSpan(key.Length + 7), CultureInfo.InvariantCulture, out int index)
            && (uint)index < (uint)points.Length
        ) {
            if (ui.input.value == "press")
            {
                m_choices[drag] = ui.input.control;
                m_choices[drag + "/gesture"] = Guid.NewGuid().ToString("N");
                m_choices[drag + "/x"] = points[index].x.ToString("R", CultureInfo.InvariantCulture);
                m_choices[drag + "/y"] = points[index].y.ToString("R", CultureInfo.InvariantCulture);
                m_choices[drag + "/extent"] = extent.ToString("R", CultureInfo.InvariantCulture);
            }
            else if (m_choices.GetValueOrDefault(drag) == ui.input.control)
            {
                gesture = m_choices[drag + "/gesture"];
                extent = float.Parse(m_choices[drag + "/extent"], CultureInfo.InvariantCulture);
                float factor = normalized ? 1 : 2 * extent;
                float x = float.Parse(m_choices[drag + "/x"], CultureInfo.InvariantCulture) + ui.input.x / w * factor;
                float y = float.Parse(m_choices[drag + "/y"], CultureInfo.InvariantCulture) - ui.input.y / h * factor;
                Vector2 point = normalized ? new Vector2(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1)) : new Vector2(x, y);
                edited = points[index] != point;
                points[index] = point;
                if (ui.input.value == "release")
                {
                    m_choices.Remove(drag);
                }
            }
        }

        ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, h + 20]));
        if (image != Guid.Empty)
        {
            ui.Add(
                new AssetEditorItem(
                    string.Empty,
                    "image",
                    string.Empty,
                    bounds: [centerX - w / 2, 10, w, h, crop.x, crop.y, crop.width, crop.height],
                    assetID: image
                )
            );
        }
        else
        {
            ui.Add(new AssetEditorItem(string.Empty, "line", string.Empty, "#525B66", [0, centerY, ui.width, centerY]));
            ui.Add(new AssetEditorItem(string.Empty, "line", string.Empty, "#525B66", [centerX, 0, centerX, h + 20]));
        }
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = Project(points[i]);
            Vector2 b = Project(points[(i + 1) % points.Length]);
            ui.Add(new AssetEditorItem(string.Empty, "line", string.Empty, "#5DDBCF", [a.x, a.y, b.x, b.y]));
            ui.Add(new AssetEditorItem(string.Empty, "fill", string.Empty, "#FFB457", [a.x - 4, a.y - 4, 8, 8]));
            ui.Add(new AssetEditorItem($"{key}/point/{i}", "hit", string.Empty, bounds: [a.x - 7, a.y - 7, 14, 14]));
        }
        ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
        return edited;

        Vector2 Project(Vector2 point)
            => normalized
               ? new Vector2(centerX + (point.x - 0.5f) * w, centerY - (point.y - 0.5f) * h)
               : new Vector2(centerX + point.x * w / (2 * extent), centerY - point.y * h / (2 * extent));
    }
}
