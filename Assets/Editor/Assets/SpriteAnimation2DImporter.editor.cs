using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

[AssetImporter(Rendering2DIds.spriteAnimationImporter)]
internal sealed class SpriteAnimation2DImporter() : NativeAssetImporter<SpriteAnimation2DAsset>(".ispriteanimation2d");
