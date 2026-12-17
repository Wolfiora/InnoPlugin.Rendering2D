using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D;

internal sealed partial class Rendering2DForm
{
    internal Guid selection { get; private set; }

    internal void Reference<T>(
        string label,
        T? value,
        Action<T?> assign,
        string? edit = null
    ) where T : AssetObject
    {
        if (Asset(label, ref value))
        {
            assign(value);
            changed = true;
        }
        if (value is { isMissing: true })
        {
            Hint("Missing " + label + ". Replace or clear the reference to change it.");
        }
        else if (edit is not null && value is not null && Button(edit))
        {
            selection = value.identity.persistentID;
        }
    }

    internal void Sorting(
        string current,
        Action<string> assign
    ) {
        Heading("Sorting");
        SortingLayer2DDefinition[] layers = frame.GetSetting<Rendering2DProjectSettings>().sortingLayers;
        int index = Array.FindIndex(layers, layer => layer.localId == current);
        if (index < 0)
        {
            Hint("Missing layer · " + current);
        }
        if (Index("Sorting Layer", ref index, layers.Select(layer => layer.name).ToArray()))
        {
            assign(layers[index].localId);
            changed = true;
        }
        Hint("Manage layers in Project Settings → Rendering → 2D.");
    }

    internal void Styles(
        byte styles,
        Action<byte> assign
    ) {
        int mask = styles;
        if (Integer("Light Blend Styles", ref mask, 0, 15))
        {
            assign((byte)mask);
            changed = true;
        }
    }

    internal void Unsigned(
        string label,
        uint current,
        Action<uint> assign
    ) {
        string value = current.ToString(CultureInfo.InvariantCulture);
        if (Text(label, ref value))
        {
            if (!uint.TryParse(value, CultureInfo.InvariantCulture, out uint candidate))
            {
                throw new ArgumentException("Enter an unsigned 32-bit integer.");
            }
            assign(candidate);
            changed = true;
        }
    }

    internal bool Advanced()
    {
        bool open = choices.GetValueOrDefault("advanced") == "open";
        if (Toggle("Advanced", ref open))
        {
            choices["advanced"] = open ? "open" : "closed";
        }
        return open;
    }

    internal void Points(
        Vector2[] points,
        Action<Vector2[]> assign
    ) {
        Hint("Drag a vertex to edit the selected shape. The Scene shows the transformed outline.");
        if (Button("Create Square"))
        {
            assign([new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1)]);
            changed = true;
            return;
        }
        if (Polygon("shape", points, false))
        {
            assign(points);
            changed = true;
        }
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 value = points[i];
            if (Float($"Point {i + 1} X", ref value.x) | Float($"Point {i + 1} Y", ref value.y))
            {
                points[i] = value;
                assign(points);
                changed = true;
            }
            if (Button($"Remove Point {i + 1}"))
            {
                assign([.. points.Take(i), .. points.Skip(i + 1)]);
                changed = true;
                return;
            }
        }
        if (Button("Add Point"))
        {
            Vector2 point = points.Length > 1 ? (points[^1] + points[0]) * 0.5f : new Vector2(points.Length, 0);
            assign([.. points, point]);
            changed = true;
        }
    }
}
