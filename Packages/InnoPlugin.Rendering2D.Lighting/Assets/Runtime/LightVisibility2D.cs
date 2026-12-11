using System;
using System.Collections.Generic;

namespace Inno.Plugin.Rendering2D.Lighting;

internal readonly record struct LightPoint2D(
    float x,
    float y
);

internal static class LightVisibility2D
{
    private const int BASE_RAYS = 128;
    private const float FULL_CIRCLE = 2 * MathF.PI;
    private const float ANGLE_EPSILON = 0.0001f;
    private const float RAY_EPSILON = 0.0001f;
    private const float DUPLICATE_ANGLE_EPSILON = 0.00001f;

    internal static LightPoint2D[] Create(
        LightPoint2D origin,
        LightPoint2D axis,
        float radius,
        float angle,
        IReadOnlyList<LightPoint2D[]> casters
    ) {
        if (!IsFinite(origin) || !float.IsFinite(radius) || radius <= 0
            || !float.IsFinite(angle) || casters.Count == 0)
        {
            return [];
        }

        float lightAngle = Math.Clamp(angle, 1f, 360f);
        float sweep = lightAngle >= 360 ? FULL_CIRCLE : lightAngle * MathF.PI / 180;
        float axisLength = MathF.Sqrt(axis.x * axis.x + axis.y * axis.y);
        axis = float.IsFinite(axisLength) && axisLength > RAY_EPSILON
            ? new LightPoint2D(axis.x / axisLength, axis.y / axisLength)
            : new LightPoint2D(0, 1);
        float start = lightAngle >= 360
            ? -MathF.PI
            : MathF.Atan2(axis.y, axis.x) - sweep * 0.5f;
        float end = start + sweep;
        int rayCount = Math.Max(8, (int)MathF.Ceiling(BASE_RAYS * sweep / FULL_CIRCLE));
        var angles = new List<float>(rayCount + 1);
        for (int i = 0; i <= rayCount; i++)
        {
            angles.Add(start + sweep * i / rayCount);
        }
        foreach (LightPoint2D[] caster in casters)
        {
            if (caster.Length < 2)
            {
                continue;
            }
            foreach (LightPoint2D vertex in caster)
            {
                if (!IsFinite(vertex))
                {
                    continue;
                }
                float localAngle = PositiveAngle(MathF.Atan2(vertex.y - origin.y, vertex.x - origin.x) - start);
                if (localAngle > sweep)
                {
                    continue;
                }
                float candidate = start + localAngle;
                if (candidate > start + ANGLE_EPSILON)
                {
                    angles.Add(candidate - ANGLE_EPSILON);
                }
                angles.Add(candidate);
                if (candidate < end - ANGLE_EPSILON)
                {
                    angles.Add(candidate + ANGLE_EPSILON);
                }
            }
        }
        angles.Sort();

        var points = new List<LightPoint2D>(angles.Count);
        float previous = float.NegativeInfinity;
        bool occluded = false;
        foreach (float rayAngle in angles)
        {
            if (rayAngle - previous <= DUPLICATE_ANGLE_EPSILON)
            {
                continue;
            }
            previous = rayAngle;
            var direction = new LightPoint2D(MathF.Cos(rayAngle), MathF.Sin(rayAngle));
            float distance = radius;
            foreach (LightPoint2D[] caster in casters)
            {
                if (caster.Length < 2)
                {
                    continue;
                }
                for (int i = 0; i < caster.Length; i++)
                {
                    LightPoint2D a = caster[i];
                    LightPoint2D b = caster[(i + 1) % caster.Length];
                    if (IsFinite(a) && IsFinite(b)
                        && TryIntersectRay(origin, direction, a, b, out float hit)
                        && hit < distance
                    ) {
                        distance = hit;
                        occluded = true;
                    }
                }
            }
            points.Add(new LightPoint2D(origin.x + direction.x * distance, origin.y + direction.y * distance));
        }
        return occluded ? points.ToArray() : [];
    }

    private static bool TryIntersectRay(
        LightPoint2D origin,
        LightPoint2D direction,
        LightPoint2D a,
        LightPoint2D b,
        out float distance
    ) {
        LightPoint2D segment = new(b.x - a.x, b.y - a.y);
        float denominator = Cross(direction, segment);
        if (!float.IsFinite(denominator) || MathF.Abs(denominator) <= RAY_EPSILON)
        {
            distance = 0;
            return false;
        }
        LightPoint2D offset = new(a.x - origin.x, a.y - origin.y);
        float rayDistance = Cross(offset, segment) / denominator;
        float segmentPosition = Cross(offset, direction) / denominator;
        if (!float.IsFinite(rayDistance) || !float.IsFinite(segmentPosition)
            || rayDistance <= RAY_EPSILON || segmentPosition < 0 || segmentPosition > 1)
        {
            distance = 0;
            return false;
        }
        distance = rayDistance;
        return true;
    }

    private static float PositiveAngle(float angle)
    {
        float normalized = angle % FULL_CIRCLE;
        return normalized < 0 ? normalized + FULL_CIRCLE : normalized;
    }

    private static float Cross(
        LightPoint2D a,
        LightPoint2D b
    ) => a.x * b.y - a.y * b.x;

    private static bool IsFinite(LightPoint2D value) => float.IsFinite(value.x) && float.IsFinite(value.y);
}
