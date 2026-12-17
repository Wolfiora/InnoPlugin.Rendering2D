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
            form.Heading("Color and Tone");
            form.Hint("Exposure, contrast, saturation, and tone mapping shape the complete camera result.");
            form.Property("Exposure", asset.exposure, value => asset.exposure = value);
            form.Property("Contrast", asset.contrast, value => asset.contrast = value, minimum: 0.0001);
            form.Property("Saturation", asset.saturation, value => asset.saturation = value, minimum: 0);
            form.Property("Tone Mapping", asset.toneMapping, value => asset.toneMapping = value);

            form.Heading("Bloom");
            form.Hint("Bloom extracts bright pixels and spreads them through a bounded downsample pyramid.");
            form.Property("Intensity", asset.bloomIntensity, value => asset.bloomIntensity = value, minimum: 0);
            form.Property("Threshold", asset.bloomThreshold, value => asset.bloomThreshold = value, minimum: 0);
            form.Property("Levels", asset.bloomLevels, value => asset.bloomLevels = value, minimum: 1, maximum: 8);
            form.Property("Scatter", asset.bloomScatter, value => asset.bloomScatter = value, minimum: 0, maximum: 1);

            form.Heading("Screen Effects");
            form.Hint("These operations are evaluated after color and bloom composition.");
            form.Property("Vignette", asset.vignette, value => asset.vignette = value, minimum: 0, maximum: 1);
            form.Property("Pixelation", asset.pixelation, value => asset.pixelation = value, minimum: 1);

            return asset;
        }
    }
}
