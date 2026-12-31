using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

internal sealed partial class Rendering2DForm(AssetEditorFrame frame)
{
    private readonly Dictionary<string, int> m_fields = new(StringComparer.Ordinal);
    private string m_section = string.Empty;

    internal Guid assetID => frame.assetID;
    internal AssetEditorInput input => frame.input;
    internal float width => Math.Max(90, input.width);
    internal List<AssetEditorItem> items { get; } = [];
    internal bool playing { get; set; }
    internal string? gesture { get; set; }

    internal void Property(string name) => items.Add(frame.Property(name));

    internal void Heading(string label)
    {
        m_section = label;
        items.Add(new AssetEditorItem(Identify(label), "heading", label));
    }

    internal void Hint(string label) => items.Add(new AssetEditorItem(Identify("hint"), "label", label));

    internal bool Button(string label)
    {
        string id = Identify(label);
        items.Add(new AssetEditorItem(id, "button", label));
        return input.control == id && input.value == "click";
    }

    internal bool Text(
        string label,
        ref string value
    ) {
        string id = Identify(label);
        items.Add(new AssetEditorItem(id, "text", label, value ?? string.Empty));
        if (input.control != id)
        {
            return false;
        }
        value = input.value;
        return true;
    }

    internal bool Toggle(
        string label,
        ref bool value
    ) {
        string id = Identify(label);
        items.Add(new AssetEditorItem(id, "toggle", label, value ? "true" : "false"));
        if (input.control != id || !bool.TryParse(input.value, out bool candidate))
        {
            return false;
        }
        value = candidate;
        return true;
    }

    internal bool Integer(
        string label,
        ref int value,
        int minimum = int.MinValue,
        int maximum = int.MaxValue
    ) {
        string id = Identify(label);
        items.Add(new AssetEditorItem(id, "number", label, value.ToString(CultureInfo.InvariantCulture), [minimum, maximum]));
        if (input.control != id || !int.TryParse(input.value, CultureInfo.InvariantCulture, out int candidate))
        {
            return false;
        }
        value = Math.Clamp(candidate, minimum, maximum);
        return true;
    }

    internal bool Float(
        string label,
        ref float value,
        float minimum = float.MinValue,
        float maximum = float.MaxValue,
        bool slider = false
    ) {
        string id = Identify(label);
        items.Add(
            new AssetEditorItem(id, slider ? "slider" : "number", label, value.ToString(CultureInfo.InvariantCulture), [minimum, maximum])
        );
        if (input.control != id
            || !float.TryParse(input.value, CultureInfo.InvariantCulture, out float candidate)
            || !float.IsFinite(candidate)
        ) {
            return false;
        }
        value = Math.Clamp(candidate, minimum, maximum);
        return true;
    }

    internal bool Choice<T>(
        string label,
        ref T value
    ) where T : struct, Enum
    {
        T[] values = Enum.GetValues<T>();
        int index = Array.IndexOf(values, value);
        if (!Index(label, ref index, Enum.GetNames<T>()))
        {
            return false;
        }
        value = values[index];
        return true;
    }

    internal bool Index(
        string label,
        ref int index,
        string[] options
    ) {
        string id = Identify(label);
        items.Add(new AssetEditorItem(id, "choice", label, index.ToString(CultureInfo.InvariantCulture), options: options));
        if (input.control != id || !int.TryParse(input.value, out int selected) || (uint)selected >= (uint)options.Length)
        {
            return false;
        }
        index = selected;
        return true;
    }

    internal bool Asset<T>(
        string label,
        ref T? value
    ) where T : AssetObject
    {
        IReadOnlyList<AssetEditorChoice> choices = frame.Choices<T>();
        string id = Identify(label);
        items.Add(
            new AssetEditorItem(
                id,
                "asset",
                label,
                options: ["None", .. choices.Select(choice => choice.path)],
                assetID: value?.identity.persistentID ?? Guid.Empty,
                choices: [Guid.Empty, .. choices.Select(choice => choice.id)]
            )
        );
        if (input.control != id)
        {
            return false;
        }
        value = frame.Find<T>(input.reference);
        return true;
    }

    internal void Canvas(float height)
        => items.Add(new AssetEditorItem(Identify("canvas"), "canvas", string.Empty, bounds: [width, height]));

    internal void EndCanvas() => items.Add(new AssetEditorItem(Identify("end"), "end", string.Empty));

    private string Identify(string label)
    {
        string path = m_section + "/" + label;
        int index = m_fields.GetValueOrDefault(path);
        m_fields[path] = index + 1;
        return index == 0 ? path : path + "/" + index;
    }
}
