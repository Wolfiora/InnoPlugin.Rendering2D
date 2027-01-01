using System;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

public sealed partial class Rendering2DAssetDocumentProvider
{
    private sealed class PostProcessDraft : Draft
    {
        protected override AssetObject Build(AssetObject source)
        {
            PostProcessProfile2DAsset asset = (PostProcessProfile2DAsset)source;
            ui.Heading("Color and Tone");
            ui.Label("Exposure, contrast, saturation, and tone mapping shape the complete camera result.");
            ui.Edit(ui.Property(nameof(asset.exposure), "Exposure"));
            ui.Edit(ui.Property(nameof(asset.contrast), "Contrast"), minimum: 0.0001);
            ui.Edit(ui.Property(nameof(asset.saturation), "Saturation"), minimum: 0);
            ui.Edit(ui.Property(nameof(asset.toneMapping), "Tone Mapping"));

            ui.Heading("Bloom");
            ui.Label("Bloom extracts bright pixels and spreads them through a bounded downsample pyramid.");
            ui.Edit(ui.Property(nameof(asset.bloomIntensity), "Intensity"), minimum: 0);
            ui.Edit(ui.Property(nameof(asset.bloomThreshold), "Threshold"), minimum: 0);
            ui.Edit(ui.Property(nameof(asset.bloomLevels), "Levels"), minimum: 1, maximum: 8);
            ui.Edit(ui.Property(nameof(asset.bloomScatter), "Scatter"), minimum: 0, maximum: 1);

            ui.Heading("Screen Effects");
            ui.Label("These operations are evaluated after color and bloom composition.");
            ui.Edit(ui.Property(nameof(asset.vignette), "Vignette"), minimum: 0, maximum: 1);
            ui.Edit(ui.Property(nameof(asset.pixelation), "Pixelation"), minimum: 1);

            return asset;
        }
    }
}
