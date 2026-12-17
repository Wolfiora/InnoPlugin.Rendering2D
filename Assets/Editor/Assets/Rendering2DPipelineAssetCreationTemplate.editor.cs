using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Creates a Render Pipeline source already configured for Rendering2D.
/// </summary>
[AssetCreationMenu(
    Rendering2DIds.pipelineCreation,
    "Rendering 2D/Render Pipeline",
    ".irenderpipeline",
    "New 2D Render Pipeline",
    groupOrder: 300,
    itemOrder: 300,
    separatorBeforeGroup: true
)]
public sealed class Rendering2DPipelineAssetCreationTemplate : AssetCreationTemplate<RenderPipelineAsset>
{
    /// <inheritdoc/>
    public override byte[] Encode(
        AssetCreationContext context,
        AssetObject asset
    ) {
        RenderPipelineAsset pipeline = (RenderPipelineAsset)asset;
        pipeline.pipelineTypeId = Rendering2DIds.pipeline;
        pipeline.pipelineState = new SerializedRenderExtensionState(
            context.services.CaptureProperties(new Rendering2DPipelineSettings())
        );
        return context.EncodeNative(pipeline);
    }
}
