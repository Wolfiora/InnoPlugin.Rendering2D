using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Mathematics;

namespace Inno.Plugin.Rendering2D;

internal sealed partial class Rendering2DForm
{
    internal bool Polygon(
        string key,
        Vector2[] points,
        bool normalized,
        Guid image = default,
        Rect crop = default
    ) {
        if (points.Length < 2)
        {
            return false;
        }
        float extent = normalized ? 1 : Math.Max(1, points.Max(p => Math.Max(Math.Abs(p.x), Math.Abs(p.y))));
        float side = Math.Max(32, Math.Min(240, width - 20));
        float w = side;
        float h = side;
        if (image != Guid.Empty && crop.width > 0 && crop.height > 0)
        {
            float fit = side / Math.Max(crop.width, crop.height);
            w = crop.width * fit;
            h = crop.height * fit;
        }
        float centerX = width / 2f;
        float centerY = h / 2f + 10;
        bool edited = false;
        string drag = key + "/vertex";
        if (input.control.StartsWith(key + "/point/", StringComparison.Ordinal)
            && int.TryParse(input.control.AsSpan(key.Length + 7), CultureInfo.InvariantCulture, out int index)
            && (uint)index < (uint)points.Length
        ) {
            if (input.value == "press")
            {
                choices[drag] = input.control;
                choices[drag + "/gesture"] = Guid.NewGuid().ToString("N");
                choices[drag + "/x"] = points[index].x.ToString("R", CultureInfo.InvariantCulture);
                choices[drag + "/y"] = points[index].y.ToString("R", CultureInfo.InvariantCulture);
                choices[drag + "/extent"] = extent.ToString("R", CultureInfo.InvariantCulture);
            }
            else if (choices.GetValueOrDefault(drag) == input.control)
            {
                gesture = choices[drag + "/gesture"];
                extent = float.Parse(choices[drag + "/extent"], CultureInfo.InvariantCulture);
                float factor = normalized ? 1 : 2 * extent;
                float x = float.Parse(choices[drag + "/x"], CultureInfo.InvariantCulture) + input.x / w * factor;
                float y = float.Parse(choices[drag + "/y"], CultureInfo.InvariantCulture) - input.y / h * factor;
                Vector2 point = normalized ? new Vector2(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1)) : new Vector2(x, y);
                edited = points[index] != point;
                points[index] = point;
                if (input.value == "release")
                {
                    choices.Remove(drag);
                }
            }
        }

        Canvas(h + 20);
        if (image != Guid.Empty)
        {
            items.Add(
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
            items.Add(new AssetEditorItem(string.Empty, "line", string.Empty, "#525B66", [0, centerY, width, centerY]));
            items.Add(new AssetEditorItem(string.Empty, "line", string.Empty, "#525B66", [centerX, 0, centerX, h + 20]));
        }
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = Project(points[i]);
            Vector2 b = Project(points[(i + 1) % points.Length]);
            items.Add(new AssetEditorItem(string.Empty, "line", string.Empty, "#5DDBCF", [a.x, a.y, b.x, b.y]));
            items.Add(new AssetEditorItem(string.Empty, "fill", string.Empty, "#FFB457", [a.x - 4, a.y - 4, 8, 8]));
            items.Add(new AssetEditorItem($"{key}/point/{i}", "hit", string.Empty, bounds: [a.x - 7, a.y - 7, 14, 14]));
        }
        EndCanvas();
        return edited;

        Vector2 Project(Vector2 point)
            => normalized
               ? new Vector2(centerX + (point.x - 0.5f) * w, centerY - (point.y - 0.5f) * h)
               : new Vector2(centerX + point.x * w / (2 * extent), centerY - point.y * h / (2 * extent));
    }
}
