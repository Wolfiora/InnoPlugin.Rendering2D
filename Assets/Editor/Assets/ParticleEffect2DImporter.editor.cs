using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

[AssetImporter(Rendering2DIds.particleEffectImporter)]
internal sealed class ParticleEffect2DImporter() : NativeAssetImporter<ParticleEffect2DAsset>(".iparticle2d");
