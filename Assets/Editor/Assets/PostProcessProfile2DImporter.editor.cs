using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

[AssetImporter(Rendering2DIds.postProcessImporter)]
internal sealed class PostProcessProfile2DImporter() : NativeAssetImporter<PostProcessProfile2DAsset>(".ipostprocess2d");
