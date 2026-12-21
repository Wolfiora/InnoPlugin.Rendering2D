using System;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

internal interface IProjectedPointerTarget : IViewPointerTarget
{
    void BindProjection(
        RenderView view,
        Func<Vector2, bool> receivesPointer
    );
}
