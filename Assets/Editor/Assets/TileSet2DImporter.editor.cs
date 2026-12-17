using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

[AssetImporter(Rendering2DIds.tileSetImporter)]
internal sealed class TileSet2DImporter() : NativeAssetImporter<TileSet2DAsset>(".itileset2d");
