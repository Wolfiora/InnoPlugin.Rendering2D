using InnoEditor.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Creates a Post Process Profile source with deterministic defaults.
/// </summary>
[AssetCreationMenu(
    Rendering2DIds.postProcessCreation,
    "Rendering 2D/Effects/Post Process Profile",
    ".ipostprocess2d",
    "New Post Process Profile",
    groupOrder: 300,
    itemOrder: 200,
    separatorBeforeGroup: true
)]
public sealed class PostProcessProfile2DAssetCreationTemplate : AssetCreationTemplate<PostProcessProfile2DAsset>;
