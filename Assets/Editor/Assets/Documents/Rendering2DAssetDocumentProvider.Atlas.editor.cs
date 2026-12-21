using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed partial class AtlasDraft : Draft
    {
        private readonly List<SpriteAtlasSlice2D> m_slices = [];
        private SpriteAtlasPackingSettings2D m_packing;
        private SpriteAtlasSource2D[] m_sources = [];
        private int m_sourceIndex;
        private int m_outlineEdge;
        private int m_gridWidth = 32;
        private int m_gridHeight = 32;
        private int m_rectX;
        private int m_rectY;
        private int m_rectWidth = 32;
        private int m_rectHeight = 32;
        private float m_pivotX = 0.5f;
        private float m_pivotY = 0.5f;
        private string m_packingStatus = string.Empty;

        protected override AssetObject Build(AssetObject source)
        {
            SpriteAtlas2DAsset asset = (SpriteAtlas2DAsset)source;
            m_packing = asset.packing;
            m_sources = asset.sources.ToArray();
            m_slices.AddRange(asset.slices.Select(CloneSlice));
            form.changed = Draw(asset) | DrawSource();
            if (form.changed)
            {
                asset.packing = m_packing;
                asset.sources = m_sources;
                asset.slices = m_slices.ToArray();
            }
            return asset;
        }

        protected override void Release()
        {
            m_sources = [];
            m_slices.Clear();
        }

        private bool Draw(SpriteAtlas2DAsset asset)
        {
            form.Heading("Packing");
            int maximumWidth = m_packing.maximumWidth;
            int maximumHeight = m_packing.maximumHeight;
            int padding = m_packing.padding;
            int extrude = m_packing.extrude;
            bool allowRotation = m_packing.allowRotation;
            bool trimTransparent = m_packing.trimTransparent;
            bool changed = form.Integer("Maximum Width", ref maximumWidth, 1);
            changed |= form.Integer("Maximum Height", ref maximumHeight, 1);
            changed |= form.Integer("Padding", ref padding, 0);
            changed |= form.Integer("Extrude", ref extrude, 0);
            changed |= form.Toggle("Allow Rotation", ref allowRotation);
            changed |= form.Toggle("Trim Transparent", ref trimTransparent);
            if (changed)
            {
                m_packing.maximumWidth = maximumWidth;
                m_packing.maximumHeight = maximumHeight;
                m_packing.padding = padding;
                m_packing.extrude = extrude;
                m_packing.allowRotation = allowRotation;
                m_packing.trimTransparent = trimTransparent;
            }

            form.Heading("Sources");
            if (form.Button("Add Texture Source"))
            {
                m_sources =
                [
                    ..m_sources,
                    new SpriteAtlasSource2D
                    {
                        name = "Source " + (m_sources.Length + 1)
                    }
                ];
                m_sourceIndex = m_sources.Length - 1;
                changed = true;
            }

            form.Hint(
                $"Sources: {m_sources.Length}   Slices: {m_slices.Count}   Pages: {asset.pages.Length}   Regions: {asset.regions.Length}"
            );
            if (m_sources.Length > 0)
            {
                string[] names = m_sources.Select(item => (
                    item.texture is null
                    ? item.name + " (missing)"
                    : $"{item.name} ({item.texture.width} x {item.texture.height})"
                )).ToArray();
                form.Index("Source", ref m_sourceIndex, names);
            }

            if (m_sources.Length > 0)
            {
                m_sourceIndex = Math.Clamp(m_sourceIndex, 0, m_sources.Length - 1);
                int sliceCount = m_slices.Count(slice => slice.sourceIndex == m_sourceIndex);
                if (form.Button($"Remove Source ({sliceCount} sprites)"))
                {
                    int removed = m_sourceIndex;
                    m_sources = m_sources.Where((
                        _,
                        index
                    ) => index != removed).ToArray();
                    m_slices.RemoveAll(slice => slice.sourceIndex == removed);
                    for (int index = 0; index < m_slices.Count; index++)
                    {
                        SpriteAtlasSlice2D slice = m_slices[index];
                        if (slice.sourceIndex > removed)
                        {
                            slice.sourceIndex--;
                        }
                        m_slices[index] = slice;
                    }

                    m_sourceIndex = Math.Max(0, removed - 1);
                    changed = true;
                }
            }

            form.Heading("Slicing");
            _ = form.Integer("Grid Width", ref m_gridWidth);
            _ = form.Integer("Grid Height", ref m_gridHeight);
            if (form.Button("Slice Grid"))
            {
                changed |= SliceGrid();
            }
            if (form.Button("Whole Source"))
            {
                changed |= AddWholeSource();
            }
            _ = form.Integer("Rect X", ref m_rectX);
            _ = form.Integer("Rect Y", ref m_rectY);
            _ = form.Integer("Rect Width", ref m_rectWidth);
            _ = form.Integer("Rect Height", ref m_rectHeight);
            _ = form.Float("Pivot X", ref m_pivotX, 0f, 1f);
            _ = form.Float("Pivot Y", ref m_pivotY, 0f, 1f);
            if (form.Button("Add Manual Slice"))
            {
                changed |= AddManualSlice();
            }
            if (form.Button("Packing Preview"))
            {
                BuildPackingPreview();
            }
            if (!string.IsNullOrWhiteSpace(m_packingStatus))
            {
                form.Hint(m_packingStatus);
            }
            changed |= DrawSourceCanvas();
            form.Heading("Regions");
            m_selectedSlice = Math.Clamp(m_selectedSlice, 0, Math.Max(0, m_slices.Count - 1));
            if (m_slices.Count > 0)
            {
                form.Index("Region", ref m_selectedSlice, m_slices.Select(slice => slice.name).ToArray());
            }

            for (int sliceIndex = 0; sliceIndex < m_slices.Count; sliceIndex++)
            {
                if (sliceIndex != m_selectedSlice)
                {
                    continue;
                }
                SpriteAtlasSlice2D slice = m_slices[sliceIndex];
                string name = slice.name ?? string.Empty;
                int x = (int)slice.pixelRect.x;
                int y = (int)slice.pixelRect.y;
                int width = (int)slice.pixelRect.width;
                int height = (int)slice.pixelRect.height;
                float pivotX = slice.pivot.x;
                float pivotY = slice.pivot.y;
                float borderLeft = slice.borderPixels.X;
                float borderBottom = slice.borderPixels.Y;
                float borderRight = slice.borderPixels.Z;
                float borderTop = slice.borderPixels.W;
                bool sliceChanged = form.Text("Name", ref name);
                sliceChanged |= form.Integer("X", ref x);
                sliceChanged |= form.Integer("Y", ref y);
                sliceChanged |= form.Integer("Width", ref width, 1);
                sliceChanged |= form.Integer("Height", ref height, 1);
                sliceChanged |= form.Float("Pivot X", ref pivotX, 0f, 1f);
                sliceChanged |= form.Float("Pivot Y", ref pivotY, 0f, 1f);
                sliceChanged |= form.Float("Border Left", ref borderLeft);
                sliceChanged |= form.Float("Border Bottom", ref borderBottom);
                sliceChanged |= form.Float("Border Right", ref borderRight);
                sliceChanged |= form.Float("Border Top", ref borderTop);
                if (sliceChanged)
                {
                    slice.name = name;
                    slice.pixelRect = new Rect(x, y, width, height);
                    slice.pivot = new Vector2(pivotX, pivotY);
                    slice.borderPixels = new System.Numerics.Vector4(
                        MathF.Max(0f, borderLeft),
                        MathF.Max(0f, borderBottom),
                        MathF.Max(0f, borderRight),
                        MathF.Max(0f, borderTop)
                    );
                    m_slices[sliceIndex] = slice;
                    changed = true;
                }

                form.Hint($"Outline: {slice.outline?.Length ?? 0} points");
                if (form.Button("Rectangle Outline"))
                {
                    slice.outline =
                    [
                        Vector2.ZERO,
                        new Vector2(1f, 0f),
                        Vector2.ONE,
                        new Vector2(0f, 1f)
                    ];
                    m_slices[sliceIndex] = slice;
                    changed = true;
                }

                if (form.Button("Automatic Outline"))
                {
                    slice.outline = [];
                    m_slices[sliceIndex] = slice;
                    changed = true;
                }

                if (slice.outline is not { Length: >= 3 } && asset.TryGetRegion(slice.id, out SpriteRegion2D packed)
                    && packed.outline is { Length: >= 3 } && form.Button("Edit Packed Outline")
                ) {
                    slice.outline = packed.outline.ToArray();
                    m_slices[sliceIndex] = slice;
                    changed = true;
                }
                if (slice.outline is { Length: >= 3 } points && (uint)slice.sourceIndex < (uint)m_sources.Length)
                {
                    Guid image = m_sources[slice.sourceIndex].texture?.identity.persistentID ?? Guid.Empty;
                    changed |= form.Polygon("outline/" + slice.id.value, points, true, image, slice.pixelRect);
                    int edge = Math.Clamp(m_outlineEdge, 0, points.Length - 1);
                    _ = form.Integer("Vertex", ref edge, 0, points.Length - 1);
                    m_outlineEdge = Math.Clamp(edge, 0, points.Length - 1);
                    if (form.Button("Split Edge"))
                    {
                        Vector2 middle = (points[m_outlineEdge] + points[(m_outlineEdge + 1) % points.Length]) * 0.5f;
                        slice.outline = [.. points.Take(m_outlineEdge + 1), middle, .. points.Skip(m_outlineEdge + 1)];
                        changed = true;
                    }
                    if (points.Length > 3 && form.Button("Remove Vertex"))
                    {
                        slice.outline = [.. points.Take(m_outlineEdge), .. points.Skip(m_outlineEdge + 1)];
                        changed = true;
                    }
                    m_slices[sliceIndex] = slice;
                }

                if (form.Button("Remove Slice"))
                {
                    m_slices.RemoveAt(sliceIndex);
                    m_selectedSlice = Math.Max(0, m_selectedSlice - 1);
                    changed = true;
                }
            }

            if (asset.pages.Length > 0)
            {
                SpriteAtlasPage2D page = asset.pages[0];
                form.Hint($"Published page · {page.width} × {page.height}");
                float scale = MathF.Min(form.width / page.width, 320f / page.height);
                form.Canvas(page.height * scale);
                form.items.Add(
                    new AssetEditorItem(
                        string.Empty,
                        "image",
                        string.Empty,
                        page.colorSourceOutputName,
                        [0, 0, page.width * scale, page.height * scale],
                        assetID: form.assetID
                    )
                );
                form.EndCanvas();
            }

            return changed;
        }

        private bool SliceGrid()
        {
            if (!TryGetSelectedSource(out TextureAsset? texture) || texture is null)
            {
                return false;
            }
            SpriteAtlasSlice2D[] slices = SpriteAtlasSlicing2D.Grid(
                m_slices,
                m_sourceIndex,
                GetSourceName(),
                texture.width,
                texture.height,
                Math.Max(1, m_gridWidth),
                Math.Max(1, m_gridHeight),
                new Vector2(m_pivotX, m_pivotY)
            );
            m_slices.Clear();
            m_slices.AddRange(slices);
            return true;
        }

        private bool AddWholeSource()
        {
            if (!TryGetSelectedSource(out TextureAsset? texture) || texture is null)
            {
                return false;
            }
            return AddSlice(CreateSlice(GetSourceName(), new Rect(0f, 0f, texture.width, texture.height)));
        }

        private bool AddManualSlice()
        {
            if (!TryGetSelectedSource(out TextureAsset? texture) || texture is null)
            {
                return false;
            }
            int width = Math.Max(1, m_rectWidth);
            int height = Math.Max(1, m_rectHeight);
            int x = Math.Max(0, m_rectX);
            int y = Math.Max(0, m_rectY);
            if ((long)x + width > texture.width || (long)y + height > texture.height)
            {
                m_packingStatus = "Manual slice is outside the selected source.";
                return false;
            }

            return AddSlice(CreateSlice($"{GetSourceName()}_{x}_{y}", new Rect(x, y, width, height)));
        }

        private bool AddSlice(SpriteAtlasSlice2D slice)
        {
            int existing = m_slices.FindIndex(
                candidate => candidate.sourceIndex == slice.sourceIndex && candidate.pixelRect == slice.pixelRect
            );
            if (existing >= 0)
            {
                m_selectedSlice = existing;
                m_packingStatus = "This rectangle already has a sprite. Its identity was preserved.";
                return false;
            }

            m_slices.Add(slice);
            m_selectedSlice = m_slices.Count - 1;
            return true;
        }

        private SpriteAtlasSlice2D CreateSlice(
            string name,
            Rect rect
        ) => new()
        {
            id = SpriteRegionId.Create(),
            name = name,
            sourceIndex = m_sourceIndex,
            pixelRect = rect,
            pivot = new Vector2(m_pivotX, m_pivotY),
            outline = []
        };

        private bool TryGetSelectedSource(out TextureAsset? texture)
        {
            if (m_sources.Length == 0)
            {
                texture = null;
                m_packingStatus = "Assign at least one source texture in the Inspector.";
                return false;
            }

            m_sourceIndex = Math.Clamp(m_sourceIndex, 0, m_sources.Length - 1);
            texture = m_sources[m_sourceIndex].texture;
            if (texture is null)
            {
                m_packingStatus = "The selected source texture is missing.";
            }
            return texture is not null;
        }

        private string GetSourceName()
        {
            string value = m_sources[m_sourceIndex].name ?? string.Empty;
            return string.IsNullOrWhiteSpace(value) ? $"Sprite {m_sourceIndex}" : value.Trim();
        }

        private void BuildPackingPreview()
        {
            try
            {
                SpriteAtlasPackResult2D result = SpriteAtlasMaxRectsPacker2D.Pack(
                    m_slices.Select(
                        slice => new SpriteAtlasPackInput2D(
                            slice.id.value,
                            Math.Max(1, (int)slice.pixelRect.width),
                            Math.Max(1, (int)slice.pixelRect.height)
                        )
                    ),
                    m_packing
                );
                m_packingStatus = $"{result.placements.Count} regions fit in {result.pages.Count} deterministic page(s).";
            }
            catch (Exception exception)when (exception is ArgumentException or OverflowException)
            {
                m_packingStatus = exception.Message;
            }
        }

        private static SpriteAtlasSlice2D CloneSlice(SpriteAtlasSlice2D source)
        {
            source.outline = source.outline?.ToArray() ?? [];
            return source;
        }
    }
}
