using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Creates a Particle Effect source with deterministic defaults.
/// </summary>
[AssetCreationMenu(
    Rendering2DIds.particleEffectCreation,
    "Rendering 2D/Effects/Particle Effect",
    ".iparticle2d",
    "New Particle Effect",
    groupOrder: 300,
    itemOrder: 100,
    separatorBeforeGroup: true
)]
public sealed class ParticleEffect2DAssetCreationTemplate : AssetCreationTemplate<ParticleEffect2DAsset>;
