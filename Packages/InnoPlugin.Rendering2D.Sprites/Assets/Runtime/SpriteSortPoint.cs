using System;
using Inno.Plugin.Rendering2D.Core;

namespace Inno.Plugin.Rendering2D.Sprites;

internal static class SpriteSortPoint
{
    internal static SortingKey CreateKey(
        int layerRank,
        int orderInLayer,
        float projectedDistance,
        Guid sceneObjectID
    ) => new(
        layerRank,
        orderInLayer,
        projectedDistance,
        sceneObjectID
    );
}
