using System;
using System.Linq;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

internal sealed partial class Rendering2DForm
{
    internal bool changed { get; set; }

    internal bool Tint(
        string label,
        ref Color value
    ) {
        bool edited = Float(label + " R", ref value.r);
        edited |= Float(label + " G", ref value.g);
        edited |= Float(label + " B", ref value.b);
        edited |= Float(label + " A", ref value.a, 0, 1);
        return edited;
    }

    internal void Property<T>(
        string label,
        T current,
        Action<T> assign,
        double? minimum = null,
        double? maximum = null
    ) {
        switch (current)
        {
            case bool flag:
                if (Toggle(label, ref flag))
                {
                    Apply(flag);
                }
                break;
            case int integer:
                if (Integer(label, ref integer, (int)(minimum ?? int.MinValue), (int)(maximum ?? int.MaxValue)))
                {
                    Apply(integer);
                }
                break;
            case float scalar:
                if (Float(label, ref scalar, (float)(minimum ?? float.MinValue), (float)(maximum ?? float.MaxValue)))
                {
                    Apply(scalar);
                }
                break;
            case Vector2 vector:
                if (Float(label + " X", ref vector.x) | Float(label + " Y", ref vector.y))
                {
                    Apply(vector);
                }
                break;
            case Color color:
                if (Tint(label, ref color))
                {
                    Apply(color);
                }
                break;
            case SpriteReference2D sprite:
                if (Sprite(label, ref sprite))
                {
                    Apply(sprite);
                }
                Preview(sprite, 96);
                break;
            case SpriteReference2D[] frames:
                if (Flipbook(label, ref frames))
                {
                    Apply(frames);
                }
                break;
            case ParticleCurve2D curve:
                if (Curve(label, ref curve))
                {
                    Apply(curve);
                }
                break;
            case ParticleGradient2D gradient:
                if (Gradient(label, ref gradient))
                {
                    Apply(gradient);
                }
                break;
            case Enum option:
                Array values = Enum.GetValues(typeof(T));
                int index = Array.IndexOf(values, option);
                if (Index(label, ref index, Enum.GetNames(typeof(T))))
                {
                    Apply(values.GetValue(index));
                }
                break;
            case MaterialAsset:
            case null when typeof(T) == typeof(MaterialAsset):
                MaterialAsset? material = current as MaterialAsset;
                if (Asset(label, ref material))
                {
                    Apply(material);
                }
                break;
            default:
                throw new InvalidOperationException($"Unsupported 2D property '{label}' of type {typeof(T)}.");
        }

        void Apply(object? replacement)
        {
            assign((T)replacement!);
            changed = true;
        }
    }

    private bool Flipbook(
        string label,
        ref SpriteReference2D[] frames
    ) {
        Hint($"{label} · {frames.Length}");
        for (int index = 0; index < frames.Length; index++)
        {
            if (Sprite($"Frame {index + 1}", ref frames[index]))
            {
                return true;
            }
            if (index > 0 && Button($"Move frame {index + 1} up"))
            {
                (frames[index - 1], frames[index]) = (frames[index], frames[index - 1]);
                return true;
            }

            if (Button($"Remove frame {index + 1}"))
            {
                frames = [.. frames.Take(index), .. frames.Skip(index + 1)];
                return true;
            }
        }

        if (!Button("Add Flipbook Frame"))
        {
            return false;
        }
        frames = [.. frames, default];
        return true;
    }
}
