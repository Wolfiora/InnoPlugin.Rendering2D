using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Mathematics;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Edits ParticleKeys2D fields through the active Inspector sample.
/// </summary>
[EditorPropertyDrawer(typeof(ParticleEffect2DAsset), nameof(ParticleEffect2DAsset.sizeOverLifetime))]
[EditorPropertyDrawer(typeof(ParticleEffect2DAsset), nameof(ParticleEffect2DAsset.colorOverLifetime))]
public sealed class ParticleKeys2DDrawer : EditorPropertyDrawer
{
    private readonly Dictionary<string, string> m_choices = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public override void Draw(
        InspectorContext ui,
        InspectorProperty property
    ) {
        if (property.name == nameof(ParticleEffect2DAsset.sizeOverLifetime))
        {
            ParticleCurve2D curve = property.Get<ParticleCurve2D>();
            if (Curve(ui, property.label, ref curve)) property.Set(curve);
        }
        else
        {
            ParticleGradient2D gradient = property.Get<ParticleGradient2D>();
            if (Gradient(ui, property.label, ref gradient)) property.Set(gradient);
        }
    }

    internal bool Curve(
        InspectorContext ui,
        string label,
        ref ParticleCurve2D curve
    ) {
        ParticleCurveKey2D[] keys = curve.keys ?? [];
        float maximum = MathF.Max(1, keys.Select(key => float.IsFinite(key.value) ? key.value : 0).DefaultIfEmpty().Max());
        ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, 72]));
        ui.Add(new AssetEditorItem(string.Empty, "fill", string.Empty, "#FF25282D", [0, 0, ui.width, 72]));
        float y = CurveY(curve.Evaluate(0), maximum);
        for (int i = 1; i <= 32; i++)
        {
            float next = CurveY(curve.Evaluate(i / 32f), maximum);
            ui.Add(
                new AssetEditorItem(string.Empty, "line", string.Empty, "#FFFFC35B", [(i - 1) * ui.width / 32, y, i * ui.width / 32, next])
            );
            y = next;
        }
        ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
        ui.Label("Birth → End of lifetime");
        float[] times = keys.Select(key => key.time).ToArray();
        int selected = SelectKey(ui, label, times);
        if (selected >= 0)
        {
            float time = keys[selected].time;
            float value = keys[selected].value;
            if (ui.Float(label + " Time", ref time, 0, 1) | ui.Float(label, ref value, 0, 10_000))
            {
                ValidateKeyTime(times, selected, time);
                keys[selected] = new ParticleCurveKey2D { time = time, value = value };
                curve.keys = keys.OrderBy(key => key.time).ToArray();
                RememberKey(label, Array.FindIndex(curve.keys, key => key.time == time));
                return true;
            }
            if (ui.Button("Remove " + label + " Key"))
            {
                curve.keys = [.. keys.Take(selected), .. keys.Skip(selected + 1)];
                return true;
            }
        }
        if (keys.Length < 64 && ui.Button("Add " + label + " Key"))
        {
            float time = NextTime(times);
            var key = new ParticleCurveKey2D { time = time, value = curve.Evaluate(time) };
            curve.keys = keys.Append(key).OrderBy(item => item.time).ToArray();
            RememberKey(label, Array.IndexOf(curve.keys, key));
            return true;
        }
        return false;
    }

    internal bool Gradient(
        InspectorContext ui,
        string label,
        ref ParticleGradient2D gradient
    ) {
        ParticleGradientKey2D[] keys = gradient.keys ?? [];
        ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, 24]));
        for (int i = 0; i < 32; i++)
        {
            Color color = gradient.Evaluate(i / 31f);
            string hex = $"#{Channel(color.a):X2}{Display(color.r):X2}{Display(color.g):X2}{Display(color.b):X2}";
            ui.Add(new AssetEditorItem(string.Empty, "fill", string.Empty, hex, [i * ui.width / 32, 0, ui.width / 32, 24]));
        }
        ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
        float[] times = keys.Select(key => key.time).ToArray();
        int selected = SelectKey(ui, label, times);
        if (selected >= 0)
        {
            float time = keys[selected].time;
            Color color = keys[selected].color;
            if (ui.Float(label + " Time", ref time, 0, 1) | Tint(ui, label, ref color))
            {
                ValidateKeyTime(times, selected, time);
                keys[selected] = new ParticleGradientKey2D { time = time, color = color };
                gradient.keys = keys.OrderBy(key => key.time).ToArray();
                RememberKey(label, Array.FindIndex(gradient.keys, key => key.time == time));
                return true;
            }
            if (ui.Button("Remove " + label + " Key"))
            {
                gradient.keys = [.. keys.Take(selected), .. keys.Skip(selected + 1)];
                return true;
            }
        }
        if (keys.Length < 64 && ui.Button("Add " + label + " Key"))
        {
            float time = NextTime(times);
            var key = new ParticleGradientKey2D { time = time, color = gradient.Evaluate(time) };
            gradient.keys = keys.Append(key).OrderBy(item => item.time).ToArray();
            RememberKey(label, Array.IndexOf(gradient.keys, key));
            return true;
        }
        return false;
    }

    private int SelectKey(
        InspectorContext ui,
        string label,
        float[] times
    ) {
        if (times.Length == 0)
        {
            ui.Label("No keys · constant default");
            return -1;
        }
        int.TryParse(m_choices.GetValueOrDefault(label + "/key"), CultureInfo.InvariantCulture, out int current);
        int selected = Math.Clamp(current, 0, times.Length - 1);
        string[] labels = times.Select((
            time,
            index
        ) => $"Key {index + 1} · {time:0.###}").ToArray();
        if (ui.Choice(label + " Key", ref selected, labels))
        {
            RememberKey(label, selected);
        }
        return selected;
    }

    private void RememberKey(
        string label,
        int selected
    ) => m_choices[label + "/key"] = selected.ToString(CultureInfo.InvariantCulture);

    private static void ValidateKeyTime(
        float[] times,
        int selected,
        float time
    ) {
        if (times[selected] != time && times.Contains(time))
        {
            throw new ArgumentException("Key times must be unique.");
        }
    }

    private static float CurveY(
        float value,
        float maximum
    ) => float.IsFinite(value) ? 71 - 70 * Math.Clamp(value / maximum, 0, 1) : 71;

    private static byte Display(float linear)
    {
        float value = float.IsFinite(linear) ? Math.Clamp(linear, 0, 1) : 0;
        return Channel(value <= 0.0031308f ? value * 12.92f : 1.055f * MathF.Pow(value, 1f / 2.4f) - 0.055f);
    }

    private static byte Channel(float value)
        => (byte)MathF.Round(255 * (float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0));

    private static float NextTime(float[] times)
    {
        if (!times.Contains(0f))
        {
            return 0f;
        }
        if (!times.Contains(1f))
        {
            return 1f;
        }
        float[] ordered = times.Order().ToArray();
        float widest = -1f;
        float result = 0.5f;
        for (int index = 1; index < ordered.Length; index++)
        {
            float width = ordered[index] - ordered[index - 1];
            if (width > widest)
            {
                widest = width;
                result = ordered[index - 1] + width * 0.5f;
            }
        }
        return result;
    }
    internal static bool Tint(
        InspectorContext ui,
        string label,
        ref Color value
    ) {
        bool edited = ui.Float(label + " R", ref value.r);
        edited |= ui.Float(label + " G", ref value.g);
        edited |= ui.Float(label + " B", ref value.b);
        edited |= ui.Float(label + " A", ref value.a, 0, 1);
        return edited;
    }
}
