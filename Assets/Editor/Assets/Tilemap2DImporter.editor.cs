using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

[AssetImporter(Rendering2DIds.tilemapImporter)]
internal sealed class Tilemap2DImporter() : NativeAssetImporter<Tilemap2DAsset>(".itilemap2d");
