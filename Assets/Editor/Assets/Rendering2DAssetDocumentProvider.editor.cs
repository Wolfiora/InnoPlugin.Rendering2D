using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents editable native assets while the host owns the draft, history and saving.
/// </summary>
[AssetEditor(typeof(SpriteAnimation2DAsset))]
[AssetEditor(typeof(SpriteAtlas2DAsset))]
[AssetEditor(typeof(TileSet2DAsset))]
[AssetEditor(typeof(Tilemap2DAsset))]
[AssetEditor(typeof(ParticleEffect2DAsset))]
[AssetEditor(typeof(PostProcessProfile2DAsset))]
public sealed partial class Rendering2DAssetDocumentProvider : IAssetCommandProvider
{
    private readonly Dictionary<Type, (Guid id, Draft view)> m_views = [];

    /// <inheritdoc/>
    public IReadOnlyList<AssetCommand> GetCommands(Type assetType)
    {
        if (assetType == typeof(SpriteAtlas2DAsset))
        {
            return [
                new AssetCommand(
                    "slice-grid",
                    "Slice a source texture into a grid while keeping matching region identities.",
                    new AssetCommandParameter("source", "integer"),
                    new AssetCommandParameter("width", "integer"),
                    new AssetCommandParameter("height", "integer")
                )
            ];
        }
        if (assetType == typeof(SpriteAnimation2DAsset))
        {
            return [
                new AssetCommand(
                    "retime-clip",
                    "Set the frame rate of an existing sprite clip.",
                    new AssetCommandParameter("clip", "text"),
                    new AssetCommandParameter("fps", "number")
                )
            ];
        }
        if (assetType == typeof(TileSet2DAsset))
        {
            return [
                new AssetCommand(
                    "rename-tile",
                    "Rename a tile without changing its ID or visuals.",
                    new AssetCommandParameter("tile", "integer"),
                    new AssetCommandParameter("name", "text")
                )
            ];
        }
        if (assetType == typeof(Tilemap2DAsset))
        {
            return [
                new AssetCommand(
                    "paint-cell",
                    "Paint a cell using an existing tile.",
                    new AssetCommandParameter("layer", "integer"),
                    new AssetCommandParameter("x", "integer"),
                    new AssetCommandParameter("y", "integer"),
                    new AssetCommandParameter("tile", "integer")
                ),
                new AssetCommand(
                    "erase-cell",
                    "Erase a cell in an existing layer.",
                    new AssetCommandParameter("layer", "integer"),
                    new AssetCommandParameter("x", "integer"),
                    new AssetCommandParameter("y", "integer")
                )
            ];
        }
        if (assetType == typeof(ParticleEffect2DAsset))
        {
            return [
                new AssetCommand(
                    "set-emission",
                    "Set the emission rate and particle budget.",
                    new AssetCommandParameter("rate", "number"),
                    new AssetCommandParameter("limit", "integer")
                )
            ];
        }
        if (assetType == typeof(PostProcessProfile2DAsset))
        {
            return [
                new AssetCommand(
                    "set-grading",
                    "Adjust exposure, contrast and saturation.",
                    new AssetCommandParameter("exposure", "number"),
                    new AssetCommandParameter("contrast", "number"),
                    new AssetCommandParameter("saturation", "number")
                )
            ];
        }
        throw new ArgumentException("Unsupported 2D document.", nameof(assetType));
    }

    /// <inheritdoc/>
    public AssetCommandResult Execute(
        AssetEditorFrame context,
        string id,
        IReadOnlyDictionary<string, string> input
    ) {
        int Integer(string key) => int.Parse(input[key], NumberStyles.Integer, CultureInfo.InvariantCulture);

        float Number(string key)
        {
            float number = float.Parse(input[key], NumberStyles.Float, CultureInfo.InvariantCulture);
            return float.IsFinite(number) ? number : throw new ArgumentException($"Expected a finite number for {key}.");
        }

        switch (context.asset)
        {
            case SpriteAtlas2DAsset atlas when id == "slice-grid":
                int index = Integer("source");
                SpriteAtlasSource2D source = atlas.sources[index];
                TextureAsset texture = source.texture ?? throw new InvalidOperationException("Assign the source texture first.");
                atlas.SetSlices(
                    SpriteAtlasSlicing2D.Grid(
                        atlas.slices,
                        index,
                        string.IsNullOrWhiteSpace(source.name) ? $"Sprite {index}" : source.name.Trim(),
                        texture.width,
                        texture.height,
                        Integer("width"),
                        Integer("height"),
                        new Vector2(0.5f, 0.5f)
                    )
                );
                break;
            case SpriteAnimation2DAsset animation when id == "retime-clip":
                SpriteAnimationClip2D[] clips = animation.clips;
                SpriteAnimationFrame2D[] frames = clips.Single(clip => clip.id == input["clip"]).frames;
                float fps = Number("fps");
                if (fps <= 0f) throw new ArgumentException("Frame rate must be positive.");
                float duration = 1f / fps;
                for (int i = 0; i < frames.Length; i++)
                {
                    frames[i].duration = duration;
                }
                animation.SetClips(clips);
                break;
            case TileSet2DAsset set when id == "rename-tile":
                TileDefinition2D[] tiles = set.tiles;
                int tile = Integer("tile");
                int position = Array.FindIndex(tiles, value => value.id == tile);
                if (position < 0) throw new ArgumentException("Unknown tile.");
                tiles[position].name = input["name"];
                set.SetTiles(tiles);
                break;
            case Tilemap2DAsset map when id is "paint-cell" or "erase-cell":
                int layer = Integer("layer");
                if (!map.TryGetLayer(layer, out _)) throw new ArgumentException("Unknown layer.");
                int x = Integer("x");
                int y = Integer("y");
                if (id == "erase-cell")
                {
                    map.RemoveCell(x, y, layer);
                    break;
                }
                int number = Integer("tile");
                if (map.tileSet is null || !map.tileSet.TryGetTile(number, out _))
                {
                    throw new ArgumentException("Unknown tile.");
                }
                map.SetCell(layer, new TilemapCell2D { x = x, y = y, tileId = number, color = Color.WHITE });
                break;
            case ParticleEffect2DAsset effect when id == "set-emission":
                effect.emissionRate = Number("rate");
                effect.maximumParticles = Integer("limit");
                if (effect.emissionRate < 0f || effect.maximumParticles <= 0)
                {
                    throw new ArgumentException("Use a non-negative rate and a positive particle budget.");
                }
                break;
            case PostProcessProfile2DAsset grade when id == "set-grading":
                grade.exposure = Number("exposure");
                grade.contrast = Number("contrast");
                grade.saturation = Number("saturation");
                break;
            default:
                throw new ArgumentException("This command does not apply to the selected asset.", nameof(id));
        }
        return new AssetCommandResult(id, context.Encode(context.asset));
    }

    /// <inheritdoc/>
    public AssetEditorPage Edit(AssetEditorFrame context)
    {
        Type type = context.asset.GetType();
        if (!m_views.TryGetValue(type, out var entry) || entry.id != context.assetID)
        {
            Draft view = context.asset switch
            {
                SpriteAnimation2DAsset => new AnimationDraft(),
                SpriteAtlas2DAsset => new AtlasDraft(),
                TileSet2DAsset => new TileSetDraft(),
                Tilemap2DAsset => new TilemapDraft(),
                ParticleEffect2DAsset => new ParticleDraft(),
                PostProcessProfile2DAsset => new PostProcessDraft(),
                _ => throw new ArgumentException("No 2D editor handles this source.", nameof(context))
            };
            m_views[type] = entry = (context.assetID, view);
        }

        return entry.view.Present(context);
    }

    private abstract class Draft
    {
        protected readonly SpriteReference2DDrawer m_sprites = new();
        protected bool m_changed;
        protected bool m_previewPlaying;
        protected string? m_editGesture;

        protected InspectorContext ui { get; private set; } = null!;

        protected abstract AssetObject Build(AssetObject source);

        protected virtual void Release() {}

        internal AssetEditorPage Present(AssetEditorFrame frame)
        {
            ui = new InspectorContext(frame);
            m_changed = false;
            m_previewPlaying = false;
            m_editGesture = null;
            try
            {
                AssetObject candidate = Build(frame.asset);
                byte[]? replacement = null;
                if (!frame.readOnly && frame.input.control.Length != 0 && (m_changed || ui.changed))
                {
                    replacement = frame.Encode(candidate);
                }
                return ui.Complete(replacement, m_previewPlaying, m_editGesture);
            }
            finally
            {
                Release();
                ui = null!;
            }
        }
    }
}
