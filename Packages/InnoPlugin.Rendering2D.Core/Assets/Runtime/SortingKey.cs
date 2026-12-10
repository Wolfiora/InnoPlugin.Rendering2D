using System;

namespace Inno.Plugin.Rendering2D.Core;

/// <summary>
/// Orders one draw item or sorting group inside its immediate parent.
/// </summary>
public readonly record struct SortingKey(
    int layerRank,
    int orderInLayer,
    float distance,
    Guid stableID
) : IComparable<SortingKey>
{
    /// <summary>
    /// Compares items from back to front, using persistent identity to break ties.
    /// </summary>
    /// <param name="other">
    /// The sibling item to compare.
    /// </param>
    /// <returns>
    /// The relative draw order.
    /// </returns>
    public int CompareTo(SortingKey other)
    {
        int byLayer = layerRank.CompareTo(other.layerRank);
        if (byLayer != 0)
        {
            return byLayer;
        }

        int byOrder = orderInLayer.CompareTo(other.orderInLayer);
        if (byOrder != 0)
        {
            return byOrder;
        }

        int backToFront = other.distance.CompareTo(distance);
        return backToFront != 0 ? backToFront : stableID.CompareTo(other.stableID);
    }
}
