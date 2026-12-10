using System;
using System.Collections.Generic;
using InnoEngine.Mathematics;
using InnoEngine.References;
using InnoEngine.Scene;
using InnoEngine.Settings;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Compares and collects hierarchical 2D sort paths.
/// </summary>
public static class SortingResolver
{
    internal static DrawItem2D[] Collect(
        ContentReadScope scope,
        View2D view,
        ICollection<SurfacePass2D> passes
    ) {
        SortingLayerSettings layers = Settings.Get<SortingLayerSettings>(SortingLayerSettings.id);
        var entries = new List<(DrawItem2D item, SortingKey[] path)>();
        var items = new List<DrawItem2D>();
        foreach (GameScene scene in scope.GetValues<GameScene>())
        {
        foreach (GameObject owner in scene.GetObjects())
        {
            if (!owner.activeInHierarchy)
            {
                continue;
            }
            foreach (GameComponent component in owner.GetComponents())
            {
                if (component is GameBehavior { isActiveAndEnabled: false })
                {
                    continue;
                }
                if (component is IDrawSource2D source)
                {
                    source.CollectDraws(view, items);
                }
                if (component is ISurfacePassSource2D passSource)
                {
                    passSource.CollectSurfacePasses(view, passes);
                }
            }
            if (items.Count == 0)
            {
                continue;
            }
            var groups = new List<SortingKey>();
            for (var node = owner.transform; node is not null; node = node.parent)
            {
                if (!node.gameObject.TryGetComponent(out SortingGroup2D? group)
                    || group is not { isActiveAndEnabled: true }
                ) {
                    continue;
                }
                groups.Add(Key(group.sortingLayer, group.orderInLayer, node.worldPosition, group.identity.persistentID));
                if (group.sortAtRoot)
                {
                    break;
                }
            }
            groups.Reverse();
            foreach (DrawItem2D item in items)
            {
                SortingKey[] path = [.. groups, Key(item.layer, item.orderInLayer, item.sortPoint, item.id)];
                entries.Add((item, path));
            }
            items.Clear();
        }
        }
        entries.Sort(static (
            a,
            b
        ) => ComparePaths(a.path, b.path));
        return entries.ConvertAll(static entry => entry.item).ToArray();

        SortingKey Key(
            Guid layer,
            int order,
            Vector3 position,
            Guid id
        ) {
            if (!layers.TryGetRank(layer, out int rank))
            {
                _ = layers.TryGetRank(Guid.Empty, out rank);
            }
            return new SortingKey(rank, order, position.z - view.position.z, id);
        }
    }

    /// <summary>
    /// Compares paths from outermost group to draw, preserving contiguous group order.
    /// </summary>
    public static int ComparePaths(
        IReadOnlyList<SortingKey> a,
        IReadOnlyList<SortingKey> b
    ) {
        int count = Math.Min(a.Count, b.Count);
        for (int index = 0; index < count; index++)
        {
            int order = a[index].CompareTo(b[index]);
            if (order != 0)
            {
                return order;
            }
        }
        return a.Count.CompareTo(b.Count);
    }
}
