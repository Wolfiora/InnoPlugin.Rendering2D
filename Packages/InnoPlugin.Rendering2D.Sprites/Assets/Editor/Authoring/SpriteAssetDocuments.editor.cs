using System;
using System.IO;
using InnoEditor.Interactions;

namespace Inno.Plugin.Rendering2D.Sprites;

/// <summary>
/// Opens the native Sprite authoring sources in the host Inspector.
/// </summary>
[EditorModule("rendering2d.sprites.documents")]
public sealed class SpriteAssetDocuments : EditorModule
{
    private IDisposable? m_registration;

    /// <inheritdoc/>
    protected override void OnStart(EditorContext context)
        => m_registration = context.documents.RegisterProvider(new Provider());

    /// <inheritdoc/>
    protected override void OnStop(EditorContext context)
    {
        m_registration?.Dispose();
        m_registration = null;
    }

    private sealed class Provider : EditorDocumentProvider
    {
        public override string id => "rendering2d.sprites.documents";
        public override bool supportsRevert => false;

        public override bool CanOpen(string assetPath)
        {
            string extension = Path.GetExtension(assetPath);
            return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".ispriteatlas2d", StringComparison.OrdinalIgnoreCase);
        }

        public override bool Save(EditorDocumentContext context) => false;
        public override bool Revert(EditorDocumentContext context) => false;
    }
}
