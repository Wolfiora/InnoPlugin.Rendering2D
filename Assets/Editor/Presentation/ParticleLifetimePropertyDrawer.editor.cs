using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using InnoEditor.Interactions;
using InnoEngine.Mathematics;
using EngineColor = InnoEngine.Mathematics.Color;

namespace Inno.Plugin.Rendering2D;

internal static class ParticleLifetimeFields
{
    internal static void Curve(
        Rendering2DDocumentFields<ParticleEffect2DAsset> view,
        ParticleCurve2D curve
    ) {
        view.Section("Size Over Lifetime");
        ParticleCurveKey2D[] keys = curve.keys ?? [];
        view.fields.Children.Add(new LifetimePreview(curve, default, false));
        for (int i = 0; i < keys.Length; i++)
        {
            int index = i;
            view.Float($"Key {i + 1} Time", keys[i].time, (asset, next) => ChangeCurve(asset, index, key => key with { time = next }), 0, 1);
            view.Float($"Key {i + 1} Size", keys[i].value, (asset, next) => ChangeCurve(asset, index, key => key with { value = next }), 0, 10000);
            view.Button($"Remove Size Key {i + 1}", () => view.Edit("Size Curve", asset =>
                asset.sizeOverLifetime = new ParticleCurve2D { keys = asset.sizeOverLifetime.keys.Where((_, position) => position != index).ToArray() }));
        }

        if (keys.Length < 64)
            view.Button("Add Size Key", () => view.Edit("Size Curve", asset =>
            {
                ParticleCurve2D current = asset.sizeOverLifetime;
                ParticleCurveKey2D[] existing = current.keys ?? [];
                if (existing.Length >= 64)
                    return;
                float time = NextTime(existing.Select(key => key.time).ToArray());
                asset.sizeOverLifetime = new ParticleCurve2D
                {
                    keys = existing.Append(new ParticleCurveKey2D { time = time, value = current.Evaluate(time) }).OrderBy(key => key.time).ToArray()
                };
            }));
    }

    internal static void Gradient(
        Rendering2DDocumentFields<ParticleEffect2DAsset> view,
        ParticleGradient2D gradient
    ) {
        view.Section("Color Over Lifetime");
        ParticleGradientKey2D[] keys = gradient.keys ?? [];
        view.fields.Children.Add(new LifetimePreview(default, gradient, true));
        for (int i = 0; i < keys.Length; i++)
        {
            int index = i;
            EngineColor color = keys[i].color;
            view.Float($"Key {i + 1} Time", keys[i].time, (asset, next) => ChangeGradient(asset, index, key => key with { time = next }), 0, 1);
            view.Float("Red", color.r, (asset, next) => Tint(asset, index, c => new EngineColor(next, c.g, c.b, c.a)), 0, 1);
            view.Float("Green", color.g, (asset, next) => Tint(asset, index, c => new EngineColor(c.r, next, c.b, c.a)), 0, 1);
            view.Float("Blue", color.b, (asset, next) => Tint(asset, index, c => new EngineColor(c.r, c.g, next, c.a)), 0, 1);
            view.Float("Alpha", color.a, (asset, next) => Tint(asset, index, c => new EngineColor(c.r, c.g, c.b, next)), 0, 1);
            view.Button($"Remove Color Key {i + 1}", () => view.Edit("Color Gradient", asset =>
                asset.colorOverLifetime = new ParticleGradient2D { keys = asset.colorOverLifetime.keys.Where((_, position) => position != index).ToArray() }));
        }

        if (keys.Length < 64)
            view.Button("Add Color Key", () => view.Edit("Color Gradient", asset =>
            {
                ParticleGradient2D current = asset.colorOverLifetime;
                ParticleGradientKey2D[] existing = current.keys ?? [];
                if (existing.Length >= 64)
                    return;
                float time = NextTime(existing.Select(key => key.time).ToArray());
                asset.colorOverLifetime = new ParticleGradient2D
                {
                    keys = existing.Append(new ParticleGradientKey2D { time = time, color = current.Evaluate(time) }).OrderBy(key => key.time).ToArray()
                };
            }));
    }

    private static void Tint(
        ParticleEffect2DAsset asset,
        int index,
        Func<EngineColor, EngineColor> edit
    ) => ChangeGradient(asset, index, key => key with { color = edit(key.color) });

    private static void ChangeCurve(
        ParticleEffect2DAsset asset,
        int index,
        Func<ParticleCurveKey2D, ParticleCurveKey2D> edit
    ) {
        ParticleCurveKey2D[] keys = (asset.sizeOverLifetime.keys ?? []).ToArray();
        if (index >= keys.Length)
            return;
        keys[index] = edit(keys[index]);
        if (keys.Select(key => key.time).Distinct().Count() == keys.Length)
            asset.sizeOverLifetime = new ParticleCurve2D { keys = keys.OrderBy(key => key.time).ToArray() };
    }

    private static void ChangeGradient(
        ParticleEffect2DAsset asset,
        int index,
        Func<ParticleGradientKey2D, ParticleGradientKey2D> edit
    ) {
        ParticleGradientKey2D[] keys = (asset.colorOverLifetime.keys ?? []).ToArray();
        if (index >= keys.Length)
            return;
        keys[index] = edit(keys[index]);
        if (keys.Select(key => key.time).Distinct().Count() == keys.Length)
            asset.colorOverLifetime = new ParticleGradient2D { keys = keys.OrderBy(key => key.time).ToArray() };
    }

    private static float NextTime(float[] existing)
        => Enumerable.Range(0, 65).Select(index => index / 64f).First(time => !existing.Contains(time));

    private sealed class LifetimePreview : Control
    {
        private readonly ParticleCurve2D m_curve;
        private readonly ParticleGradient2D m_gradient;
        private readonly bool m_showGradient;

        internal LifetimePreview(
            ParticleCurve2D curve,
            ParticleGradient2D gradient,
            bool showGradient
        ) {
            m_curve = curve;
            m_gradient = gradient;
            m_showGradient = showGradient;
            Height = showGradient ? 24 : 64;
            IsHitTestVisible = false;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            if (m_showGradient)
            {
                var brush = new LinearGradientBrush();
                for (int i = 0; i <= 32; i++)
                {
                    float time = i / 32f;
                    EngineColor color = m_gradient.Evaluate(time);
                    brush.GradientStops.Add(new GradientStop(
                        Avalonia.Media.Color.FromArgb(Channel(color.a), Channel(color.r), Channel(color.g), Channel(color.b)),
                        time
                    ));
                }
                context.FillRectangle(brush, new Avalonia.Rect(Bounds.Size));
                return;
            }

            float maximum = MathF.Max(1, (m_curve.keys ?? []).Select(key => key.value).DefaultIfEmpty(1).Max());
            var pen = new Pen(Brushes.Goldenrod, 1.5);
            Point prior = PointAt(0);
            for (int i = 1; i <= 32; i++)
            {
                Point next = PointAt(i / 32f);
                context.DrawLine(pen, prior, next);
                prior = next;
            }

            Point PointAt(float time)
                => new(time * Bounds.Width, (1 - Math.Clamp(m_curve.Evaluate(time) / maximum, 0, 1)) * Bounds.Height);
        }

        private static byte Channel(float value) => (byte)MathF.Round(Math.Clamp(value, 0, 1) * byte.MaxValue);
    }
}
