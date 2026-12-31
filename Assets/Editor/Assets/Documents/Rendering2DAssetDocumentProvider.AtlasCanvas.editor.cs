using System;
using InnoEditor.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed partial class AtlasDraft
    {
        private int m_selectedSlice;
        private Rect m_dragRect;
        private string? m_drag;
        private float m_dragScale;

        private bool DrawSource()
        {
            if (m_sources.Length == 0)
            {
                return false;
            }
            ui.Heading("Selected Source");
            m_sourceIndex = Math.Clamp(m_sourceIndex, 0, m_sources.Length - 1);
            ref SpriteAtlasSource2D source = ref m_sources[m_sourceIndex];
            string name = source.name ?? string.Empty;
            TextureAsset? color = source.texture;
            TextureAsset? normal = source.normalMap;
            TextureAsset? emission = source.emissionMap;
            bool changed = ui.Text("Name", ref name);
            changed |= ui.Asset("Color Texture", ref color);
            changed |= ui.Asset("Normal Map", ref normal);
            changed |= ui.Asset("Emission Map", ref emission);
            if (changed)
            {
                source.name = name;
                source.texture = color;
                source.normalMap = normal;
                source.emissionMap = emission;
            }
            return changed;
        }

        private bool DrawSourceCanvas()
        {
            if (!TryGetSelectedSource(out TextureAsset? texture) || texture is null || texture.isMissing)
            {
                return false;
            }
            if (texture.width < 1 || texture.height < 1)
            {
                return false;
            }

            ui.Heading("Source Canvas");
            ui.Label("Select a sprite, drag its body to move it, or drag its lower-right corner to resize it.");
            float scale = MathF.Min(ui.width / texture.width, 320f / texture.height);
            ui.Add(new AssetEditorItem(ui.NextID("canvas"), "canvas", string.Empty, bounds: [ui.width, texture.height * scale]));
            ui.Add(
                new AssetEditorItem(
                    string.Empty,
                    "image",
                    string.Empty,
                    bounds: [0, 0, texture.width * scale, texture.height * scale],
                    assetID: texture.identity.persistentID
                )
            );
            bool changed = false;
            for (int index = 0; index < Math.Min(m_slices.Count, 4096); index++)
            {
                SpriteAtlasSlice2D slice = m_slices[index];
                if (slice.sourceIndex != m_sourceIndex)
                {
                    continue;
                }
                string move = "move/" + slice.id.value;
                string resize = "resize/" + slice.id.value;
                bool resizing = ui.input.control == resize;
                if (resizing || ui.input.control == move)
                {
                    if (ui.input.value == "press")
                    {
                        m_selectedSlice = index;
                        m_dragRect = slice.pixelRect;
                        m_dragScale = scale;
                        m_drag = Guid.NewGuid().ToString("N");
                    }
                    else if (m_drag is not null && m_selectedSlice == index)
                    {
                        float dx = MathF.Round(ui.input.x / m_dragScale);
                        float dy = MathF.Round(ui.input.y / m_dragScale);
                        float x = Math.Clamp(m_dragRect.x, 0, texture.width - 1);
                        float y = Math.Clamp(m_dragRect.y, 0, texture.height - 1);
                        float w = Math.Clamp(m_dragRect.width, 1, texture.width);
                        float h = Math.Clamp(m_dragRect.height, 1, texture.height);
                        slice.pixelRect = resizing
                            ? new Rect(x, y, Math.Clamp(w + dx, 1, texture.width - x), Math.Clamp(h + dy, 1, texture.height - y))
                            : new Rect(Math.Clamp(x + dx, 0, texture.width - w), Math.Clamp(y + dy, 0, texture.height - h), w, h);
                        m_slices[index] = slice;
                        changed = true;
                        m_editGesture = m_drag;
                        if (ui.input.value == "release")
                        {
                            m_drag = null;
                        }
                    }
                }

                Rect area = slice.pixelRect;
                float[] body = [area.x * scale, area.y * scale, area.width * scale, area.height * scale];
                float grip = Math.Clamp(Math.Min(body[2], body[3]) * 0.3f, 2, 10);
                float[] corner = [body[0] + body[2] - grip, body[1] + body[3] - grip, grip, grip];
                string color = m_selectedSlice == index ? "#FFAD37" : "#B0BEC5";
                ui.Add(new AssetEditorItem(string.Empty, "rect", string.Empty, color, body));
                ui.Add(new AssetEditorItem(string.Empty, "fill", string.Empty, color, corner));
                ui.Add(new AssetEditorItem(move, "hit", string.Empty, bounds: body));
                ui.Add(new AssetEditorItem(resize, "hit", string.Empty, bounds: corner));
            }
            ui.Add(new AssetEditorItem(ui.NextID("end"), "end", string.Empty));
            return changed;
        }
    }
}
