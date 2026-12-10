using Inno.Plugin.Rendering2D.Core;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D.Sprites;

[EditorPropertyDrawer(typeof(SpriteRenderer2D), nameof(SpriteRenderer2D.sortingLayer))]
internal sealed class SpriteRendererLayerDrawer(EditorContext context) : SortingLayerDrawer(context);

[EditorPropertyDrawer(typeof(SpriteMask2D), nameof(SpriteMask2D.backLayer))]
internal sealed class SpriteMaskBackLayerDrawer(EditorContext context) : SortingLayerDrawer(context);

[EditorPropertyDrawer(typeof(SpriteMask2D), nameof(SpriteMask2D.frontLayer))]
internal sealed class SpriteMaskFrontLayerDrawer(EditorContext context) : SortingLayerDrawer(context);
