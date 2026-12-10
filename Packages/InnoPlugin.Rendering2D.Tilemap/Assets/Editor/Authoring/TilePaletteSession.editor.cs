using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Inno.Plugin.Rendering2D.Sprites;
using InnoEditor.Assets;
using InnoEditor.Interactions;
using InnoEngine.Assets;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Shares the Tile Palette's current target and brush with the Scene 2D tool in one editor workspace.
/// </summary>
[EditorModule("rendering2d.tilemap.palette")]
public sealed class TilePaletteSession : EditorModule
{
    private Guid m_paletteID;
    private TileAsset? m_paletteTile;
    private SpriteAsset? m_paletteSprite;

    /// <summary>
    /// Gets the current Palette asset if it is available.
    /// </summary>
    public TilePaletteAsset? palette => m_paletteID != Guid.Empty
        && Assets.TryLoad(m_paletteID, out TilePaletteAsset? asset) && asset is { isMissing: false } ? asset : null;

    /// <summary>
    /// Gets the current Palette reference token for the asset field.
    /// </summary>
    public string? paletteReference { get; private set; }

    /// <summary>
    /// Gets the current Tile reference token for the asset field.
    /// </summary>
    public string? tileReference { get; private set; }

    /// <summary>
    /// Gets the current Sprite reference token for the asset field.
    /// </summary>
    public string? spriteReference { get; private set; }

    /// <summary>
    /// Gets or sets an explicit Scene Tilemap selected from the Hierarchy.
    /// </summary>
    public Tilemap2D? target { get; set; }

    /// <summary>
    /// Gets or sets the Tile sample and its brush rotation and mirrors.
    /// </summary>
    public TilemapCell brush { get; set; } = new();

    /// <summary>
    /// Gets or sets the operation used by the next Scene 2D stroke.
    /// </summary>
    public TileBrushMode mode { get; set; } = TileBrushMode.Paint;

    /// <summary>
    /// Gets the first corner of the active Scene cell selection.
    /// </summary>
    public GridCell? selectionStart { get; internal set; }

    /// <summary>
    /// Gets the second corner of the active Scene cell selection.
    /// </summary>
    public GridCell? selectionEnd { get; internal set; }

    internal Tilemap2D? selectionTarget { get; set; }

    /// <summary>
    /// Gets the last Scene Tilemap edit error, or null when the brush is available.
    /// </summary>
    public string? error { get; internal set; }

    /// <summary>
    /// Updates the status displayed in the Tile Palette.
    /// </summary>
    /// <param name="message">
    /// An error message, or null to clear the current error.
    /// </param>
    public void Report(string? message) => error = message;

    /// <summary>
    /// Opens the Palette selected by the reference field.
    /// </summary>
    /// <param name="token">
    /// An asset reference from the editor, or null.
    /// </param>
    public void SelectPalette(string? token)
    {
        paletteReference = token;
        m_paletteID = ReadID(token);
        Report(null);
    }

    /// <summary>
    /// Sets the active brush Tile from an asset reference.
    /// </summary>
    /// <param name="token">
    /// An asset reference from the editor, or null.
    /// </param>
    public void SelectTile(string? token)
    {
        tileReference = token;
        m_paletteTile = Find<TileAsset>(token);
        m_paletteSprite = null;
        brush = brush with { tile = m_paletteTile };
    }

    /// <summary>
    /// Selects a Sprite to convert to a Tile on the next Palette edit.
    /// </summary>
    /// <param name="token">
    /// An asset reference from the editor, or null.
    /// </param>
    public void SelectSprite(string? token)
    {
        spriteReference = token;
        m_paletteSprite = Find<SpriteAsset>(token);
        m_paletteTile = null;
    }

    /// <summary>
    /// Runs the editor's project asset creation command for a Palette.
    /// </summary>
    /// <param name="context">
    /// The current editor workspace.
    /// </param>
    public void CreatePalette(EditorContext context)
    {
        var request = new AssetCreationRequest { template = "rendering2d.tilemap.create-palette" };
        EditorActionResult result = context.actions.Execute(new EditorActionRequest(
            AssetActionIDs.CREATE_ASSET,
            "Inno.Editor.Assets/Inno.Editor.Assets.AssetCreationRequest",
            JsonSerializer.Serialize(request)
        ));
        Report(result.succeeded ? null : result.message);
    }

    /// <summary>
    /// Samples a cell into the Scene brush or saves the currently selected Tile at that address.
    /// </summary>
    /// <param name="address">
    /// The Palette cell coordinate.
    /// </param>
    /// <param name="editing">
    /// True when editing the Palette instead of sampling.
    /// </param>
    public void ChooseCell(
        GridCell address,
        bool editing
    ) {
        if (palette is not { } asset)
        {
            return;
        }
        if (!editing)
        {
            TilemapCell sample = asset.cells.LastOrDefault(cell => cell.address == address);
            if (sample.tile is not null)
            {
                brush = sample;
                mode = TileBrushMode.Paint;
                m_paletteTile = null;
                m_paletteSprite = null;
                Report(null);
            }
            return;
        }
        if (asset.assetPath.source != AssetSourceID.project)
        {
            return;
        }
        try
        {
            TileAsset? tile = mode == TileBrushMode.Erase ? null
                : m_paletteSprite is { } sprite ? EnsureTile(asset, sprite)
                : m_paletteTile ?? brush.tile;
            if (tile is null && mode != TileBrushMode.Erase)
            {
                Report("Choose a Tile or Sprite before painting the palette.");
                return;
            }
            var cells = asset.cells.Where(cell => cell.address != address).ToList();
            if (tile is not null)
            {
                cells.Add(brush with { x = address.x, y = address.y, z = address.z, tile = tile });
            }
            bool saved = EditorAssets.Save(asset.assetPath, new TilePaletteAsset
            {
                cells = cells.OrderBy(static cell => cell.z).ThenBy(static cell => cell.y)
                    .ThenBy(static cell => cell.x).ToArray()
            });
            Report(saved ? null : "The palette could not be saved.");
        }
        catch (InvalidOperationException exception)
        {
            Report(exception.Message);
        }
    }

    private static TileAsset EnsureTile(
        TilePaletteAsset palette,
        SpriteAsset sprite
    ) {
        string directory = Path.GetDirectoryName(palette.assetPath.localPath) ?? string.Empty;
        Guid id = sprite.identity.persistentID;
        AssetPath path = AssetPath.Project(Path.Combine(directory, $"Tile-{id:N}.itile2d").Replace('\\', '/'));
        if (Assets.TryLoad(path, out TileAsset? found) && found is { isMissing: false })
        {
            return found;
        }
        return EditorAssets.Save(path, new TileAsset { sprite = sprite }) && Assets.TryLoad(path, out found)
               && found is { isMissing: false }
            ? found
            : throw new InvalidOperationException("The Sprite could not be saved as a Tile.");
    }

    private static Guid ReadID(string? token)
    {
        if (token is null)
        {
            return Guid.Empty;
        }
        ReadOnlySpan<char> text = token.AsSpan();
        int start = text.IndexOf('/') + 1;
        int length = text[start..].IndexOf('/');
        return start > 0 && length > 0 && Guid.TryParse(text.Slice(start, length), out Guid id) ? id : Guid.Empty;
    }

    private static TAsset? Find<TAsset>(string? token) where TAsset : AssetObject
        => Assets.TryLoad(ReadID(token), out TAsset? asset) && asset is { isMissing: false } ? asset : null;

    /// <summary>
    /// Finds the Tilemap component of an editor selection.
    /// </summary>
    /// <param name="selection">
    /// A selected Scene object or component.
    /// </param>
    /// <returns>
    /// A live Tilemap on the selected object, or null.
    /// </returns>
    public static Tilemap2D? FindTilemap(object? selection)
    {
        GameObject? owner = selection switch
        {
            GameObject { isDestroyed: false } gameObject => gameObject,
            GameComponent { isDestroyed: false } component => component.gameObject,
            _ => null
        };
        return owner is not null && owner.TryGetComponent(out Tilemap2D? map) ? map : null;
    }

    /// <inheritdoc/>
    protected override void OnStop(EditorContext context)
    {
        target = null;
        selectionTarget = null;
        selectionStart = null;
        selectionEnd = null;
        error = null;
        brush = new TilemapCell();
    }
}

/// <summary>
/// Selects how Scene 2D interprets the next Tile Palette gesture.
/// </summary>
public enum TileBrushMode
{
    /// <summary>Samples a Tile and its overrides.</summary>
    Pick,
    /// <summary>Applies the current Tile sample to the pointer path.</summary>
    Paint,
    /// <summary>Fills the dragged rectangle with the current Tile sample.</summary>
    BoxFill,
    /// <summary>Removes cells along the pointer path.</summary>
    Erase,
    /// <summary>Fills adjacent matching cells in the current plane.</summary>
    FloodFill,
    /// <summary>Selects the dragged cell rectangle without editing it.</summary>
    Select,
    /// <summary>Moves the occupied cells of the current selection.</summary>
    Move
}
