using InnoEditor.Rendering;
using InnoEditor.Shaders;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Provides a neutral unlit Sprite swatch without creating a Scene or altering a Material asset.
/// </summary>
[ShaderPreviewProvider("inno.rendering.2d.sprite")]
public sealed class SpriteShaderPreview : ShaderPreviewProvider
{
    /// <inheritdoc/>
    public override EditorViewportLayer CreateLayer(ShaderPreviewContext context)
    {
        var data = new RenderFrameData();
        data.Set(SpritePreviewPipeline.channel, context);
        var pipeline = new RenderPipelineAsset { pipelineTypeId = SpritePreviewPipeline.PIPELINE_ID };
        return new EditorViewportLayer(SpritePreviewPipeline.PIPELINE_ID, pipeline, data, 0);
    }
}
