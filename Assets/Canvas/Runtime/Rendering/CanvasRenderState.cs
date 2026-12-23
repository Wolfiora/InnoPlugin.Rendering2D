using System.Collections.Generic;
using InnoEngine.UI;

namespace Inno.Plugin.Rendering2D.Canvas;

internal sealed class CanvasRenderState
{
    internal Dictionary<UIMeshHandle, UIMeshUpdate> meshes { get; } = [];
    internal Dictionary<UITextureHandle, UITextureUpdate> textures { get; } = [];
}
