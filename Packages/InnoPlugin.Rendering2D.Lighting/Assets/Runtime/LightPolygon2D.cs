using System;
using System.Collections.Generic;
using InnoEngine.Mathematics;

namespace Inno.Plugin.Rendering2D.Lighting;

internal static class LightPolygon2D
{
    internal static int[] Triangulate(ReadOnlySpan<Vector3> polygon)
    {
        var remaining = new List<int>(polygon.Length);
        var triangles = new List<int>();
        float area = 0;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector3 a = polygon[i];
            Vector3 b = polygon[(i + 1) % polygon.Length];
            area += a.x * b.y - a.y * b.x;
            remaining.Add(i);
        }
        if (!float.IsFinite(area) || area == 0)
        {
            return [];
        }

        float winding = MathF.Sign(area);
        while (remaining.Count >= 3)
        {
            bool cut = false;
            for (int i = 0; i < remaining.Count; i++)
            {
                int a = remaining[(i + remaining.Count - 1) % remaining.Count];
                int b = remaining[i];
                int c = remaining[(i + 1) % remaining.Count];
                if (winding * Cross(polygon[a], polygon[b], polygon[c]) <= 0)
                {
                    continue;
                }
                bool blocked = false;
                foreach (int vertex in remaining)
                {
                    if (vertex != a && vertex != b && vertex != c
                        && winding * Cross(polygon[a], polygon[b], polygon[vertex]) >= 0
                        && winding * Cross(polygon[b], polygon[c], polygon[vertex]) >= 0
                        && winding * Cross(polygon[c], polygon[a], polygon[vertex]) >= 0)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked)
                {
                    continue;
                }
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
                remaining.RemoveAt(i);
                cut = true;
                break;
            }
            if (!cut)
            {
                return [];
            }
        }
        return triangles.ToArray();
    }

    private static float Cross(
        Vector3 a,
        Vector3 b,
        Vector3 c
    ) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
}
