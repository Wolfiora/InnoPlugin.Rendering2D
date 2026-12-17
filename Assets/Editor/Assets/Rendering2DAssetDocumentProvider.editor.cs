using System;
using System.Collections.Generic;
using InnoEditor.Assets;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents editable native assets while the host owns the draft, history and saving.
/// </summary>
public sealed partial class Rendering2DAssetDocumentProvider : IAssetEditor
{
    private readonly Dictionary<Type, (Guid id, Draft view)> m_views = [];

    /// <inheritdoc/>
    public IReadOnlyList<Type> assetTypes { get; } =
    [
        typeof(SpriteAnimation2DAsset),
        typeof(SpriteAtlas2DAsset),
        typeof(TileSet2DAsset),
        typeof(Tilemap2DAsset),
        typeof(ParticleEffect2DAsset),
        typeof(PostProcessProfile2DAsset)
    ];

    /// <inheritdoc/>
    public AssetEditorPage Edit(AssetEditorFrame context)
    {
        Type type = context.asset.GetType();
        if (!m_views.TryGetValue(type, out var entry) || entry.id != context.assetID)
        {
            Draft view = context.asset switch
            {
                SpriteAnimation2DAsset => new AnimationDraft(),
                SpriteAtlas2DAsset => new AtlasDraft(),
                TileSet2DAsset => new TileSetDraft(),
                Tilemap2DAsset => new TilemapDraft(),
                ParticleEffect2DAsset => new ParticleDraft(),
                PostProcessProfile2DAsset => new PostProcessDraft(),
                _ => throw new ArgumentException("No 2D editor handles this source.", nameof(context))
            };
            m_views[type] = entry = (context.assetID, view);
        }

        return entry.view.Present(context);
    }

    private abstract class Draft
    {
        private readonly Dictionary<string, string> m_choices = new(StringComparer.Ordinal);

        protected Rendering2DForm form { get; private set; } = null!;

        protected abstract AssetObject Build(AssetObject source);

        protected virtual void Release() {}

        internal AssetEditorPage Present(AssetEditorFrame frame)
        {
            form = new Rendering2DForm(frame) { choices = m_choices };
            try
            {
                AssetObject candidate = Build(frame.asset);
                byte[]? replacement = null;
                if (!frame.readOnly && frame.input.control.Length != 0 && form.changed)
                {
                    replacement = frame.Encode(candidate);
                }
                return new AssetEditorPage(form.items.ToArray(), replacement, form.playing, form.gesture);
            }
            finally
            {
                Release();
                form = null!;
            }
        }
    }
}
