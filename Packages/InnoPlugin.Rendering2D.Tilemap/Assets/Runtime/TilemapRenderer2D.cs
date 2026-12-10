using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Inno.Plugin.Rendering2D.Core;
using Inno.Plugin.Rendering2D.Sprites;
using InnoEngine.Core;
using InnoEngine.Mathematics;
using InnoEngine.Reflection;
using InnoEngine.Rendering;
using InnoEngine.Scene;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Tilemap;

/// <summary>
/// Submits Tilemap visuals through the active Rendering2D output.
/// </summary>
[StableTypeID("e9b43fd0-bd80-4d0a-825d-52f6dd282071")]
public sealed class TilemapRenderer2D : GameBehavior, IDrawSource2D
{
    /// <summary>
    /// Gets or sets the order in which cells are submitted within a chunk.
    /// </summary>
    [SerializableProperty]
    public TilemapSortOrder sortOrder { get; set; }

    /// <summary>
    /// Gets or sets how cells group for sorting.
    /// </summary>
    [SerializableProperty]
    public TilemapRenderMode mode { get; set; }

    /// <summary>
    /// Gets or sets the optional Sprite-compatible material override.
    /// </summary>
    [SerializableProperty]
    public MaterialAsset? material { get; set; }

    /// <summary>
    /// Gets or sets the stable sorting layer identity.
    /// </summary>
    [SerializableProperty]
    public Guid sortingLayer { get; set; }

    /// <summary>
    /// Gets or sets the relative order in the sorting layer.
    /// </summary>
    [SerializableProperty]
    public int orderInLayer { get; set; }

    /// <summary>
    /// Gets or sets how Sprite Masks affect Tilemap cells.
    /// </summary>
    [SerializableProperty]
    public SpriteMaskInteraction maskInteraction { get; set; }

    /// <inheritdoc/>
    public void CollectDraws(
        View2D view,
        ICollection<DrawItem2D> draws
    ) {
        if (!gameObject.TryGetComponent(out Tilemap2D? map) || map is not { isActiveAndEnabled: true }
            || map.FindGrid() is not { } grid)
        {
            return;
        }
        ulong frame = (ulong)Math.Clamp((double)Time.time * map.animationFrameRate, 0, long.MaxValue);
        Transform transform = gameObject.transform;
        bool reverseX = (sortOrder & TilemapSortOrder.Left) != 0;
        bool reverseY = (sortOrder & TilemapSortOrder.Down) != 0;
        var cells = map.OccupiedCells()
            .OrderBy(static cell => cell.z)
            .ThenBy(cell => reverseY ? -(long)cell.y : cell.y)
            .ThenBy(cell => reverseX ? -(long)cell.x : cell.x);
        foreach (var group in cells.GroupBy(cell => mode == TilemapRenderMode.Individual ? cell.address
                     : new GridCell(cell.x >> 4, cell.y >> 4, cell.z)))
        {
            var sprites = new SpriteDrawBatch();
            foreach (TilemapCell cell in group)
            {
                if (cell.tile is not { isMissing: false } tile)
                {
                    continue;
                }
                TileVisual visual = TileRuleResolver.Resolve(tile, cell.address, map.GetTile, frame);
                if (visual.sprite is not { isMissing: false } sprite || sprite.rect.width <= 0 || sprite.rect.height <= 0
                    || !float.IsFinite(sprite.pixelsPerUnit) || sprite.pixelsPerUnit <= 0)
                {
                    continue;
                }
                float width = sprite.rect.width / sprite.pixelsPerUnit;
                float height = sprite.rect.height / sprite.pixelsPerUnit;
                float left = -width * sprite.pivot.x;
                float bottom = -height * sprite.pivot.y;
                Vector3 anchor = transform.TransformPoint(grid.CellToLocal(cell.address, map.tileAnchor));
                int turns = (visual.quarterTurns + cell.quarterTurns) & 3;
                Vector3 origin = Position(left, bottom);
                Vector3 right = Position(left + width, bottom);
                Vector3 top = Position(left, bottom + height);
                if (OutsideView(view, origin, right, top))
                {
                    continue;
                }
                sprites.Add(sprite, origin, right, top, Multiply(Multiply(tile.color, map.color), cell.color), material);

                Vector3 Position(
                    float x,
                    float y
                ) {
                    if (visual.flipX ^ cell.flipX)
                    {
                        x = -x;
                    }
                    if (visual.flipY ^ cell.flipY)
                    {
                        y = -y;
                    }
                    (x, y) = turns switch
                    {
                        1 => (y, -x),
                        2 => (-x, -y),
                        3 => (-y, x),
                        _ => (x, y)
                    };
                    return anchor + transform.TransformPoint(new Vector3(x, y, 0)) - transform.worldPosition;
                }
            }
            if (sprites.Capture(gameObject.scene, sortingLayer, orderInLayer, maskInteraction) is not { } prepare)
            {
                continue;
            }
            GridCell address = group.First().address;
            Vector3 sortPoint = transform.TransformPoint(grid.CellToLocal(address, map.tileAnchor));
            draws.Add(new DrawItem2D(Identity(group.Key), sortingLayer, orderInLayer, sortPoint, null)
            {
                requiresStencil = maskInteraction != SpriteMaskInteraction.None,
                prepare = prepare
            });
        }
    }

    private Guid Identity(GridCell key)
    {
        Span<byte> bytes = stackalloc byte[16];
        identity.persistentID.TryWriteBytes(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes, BinaryPrimitives.ReadInt32LittleEndian(bytes) ^ key.x);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) ^ key.y);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[8..], BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]) ^ key.z);
        return new Guid(bytes);
    }

    private static bool OutsideView(
        View2D view,
        Vector3 origin,
        Vector3 right,
        Vector3 top
    ) {
        Vector4 a = Clip(origin);
        Vector4 b = Clip(right);
        Vector4 c = Clip(top);
        Vector4 d = Clip(right + top - origin);
        return (a.x < -a.w && b.x < -b.w && c.x < -c.w && d.x < -d.w)
            || (a.x > a.w && b.x > b.w && c.x > c.w && d.x > d.w)
            || (a.y < -a.w && b.y < -b.w && c.y < -c.w && d.y < -d.w)
            || (a.y > a.w && b.y > b.w && c.y > c.w && d.y > d.w);

        Vector4 Clip(Vector3 point) => Vector4.Transform(
            Vector4.Transform(new Vector4(point.x, point.y, point.z, 1), view.view),
            view.projection
        );
    }

    private static Color Multiply(
        Color a,
        Color b
    ) => new(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
}

/// <summary>
/// Chooses how a Tilemap participates in Scene 2D sorting.
/// </summary>
public enum TilemapRenderMode
{
    /// <summary>
    /// Sorts cells together in sixteen-by-sixteen chunks.
    /// </summary>
    Chunk,

    /// <summary>
    /// Sorts cells individually among other draws.
    /// </summary>
    Individual
}

/// <summary>
/// Describes the traversal of cells inside a Tilemap chunk.
/// </summary>
[Flags]
public enum TilemapSortOrder
{
    /// <summary>
    /// Traverses toward increasing coordinates.
    /// </summary>
    RightUp,

    /// <summary>
    /// Traverses toward decreasing horizontal coordinates.
    /// </summary>
    Left = 1,

    /// <summary>
    /// Traverses toward decreasing vertical coordinates.
    /// </summary>
    Down = 2,

    /// <summary>
    /// Traverses toward decreasing coordinates on both axes.
    /// </summary>
    LeftDown = Left | Down
}
