using System;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using InnoEditor.Aavalonia;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Assets;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents sprite sources by asset and region name while keeping storage identities private.
/// </summary>
public abstract class SpriteReferencePropertyDrawer : EditorPropertyDrawer
{
    private readonly Rendering2DSpritePreviewModule m_thumbnails;
    private readonly IEditorPreviewService m_previews;
    private readonly AvaloniaPreviewControls m_controls;

    /// <summary>
    /// Creates a drawer backed by the current generation's thumbnail service.
    /// </summary>
    /// <param name="thumbnails">
    /// Mounted sprite thumbnail factory.
    /// </param>
    /// <param name="previews">
    /// Session-owned offscreen rendering service.
    /// </param>
    /// <param name="controls">
    /// Factory for the current presentation's preview surfaces.
    /// </param>
    protected SpriteReferencePropertyDrawer(
        Rendering2DSpritePreviewModule thumbnails,
        IEditorPreviewService previews,
        AvaloniaPreviewControls controls
    ) {
        m_thumbnails = thumbnails;
        m_previews = previews;
        m_controls = controls;
    }

    /// <inheritdoc/>
    protected override bool BuildContent(
        EditorPanelContent content,
        EditorInspectorTarget target,
        string valueJson,
        Action<string> setValue
    ) {
        if (target.isReadOnly)
            return false;

        using JsonDocument document = JsonDocument.Parse(valueJson);
        JsonElement value = document.RootElement;
        string? atlasToken = ReadToken(value, "atlas");
        string? textureToken = ReadToken(value, "texture");
        string? regionID = value.TryGetProperty("regionId", out JsonElement region)
            ? ReadToken(region, "value")
            : null;
        SpriteAtlas2DAsset? atlas = Load<SpriteAtlas2DAsset>(atlasToken);
        TextureAsset? texture = Load<TextureAsset>(textureToken);
        var sprite = new SpriteReference2D
        {
            atlas = atlas,
            texture = texture,
            regionId = string.IsNullOrWhiteSpace(regionID) ? default : new SpriteRegionId(regionID)
        };

        content.UsePropertySection();
        content.AddAssetReference<TextureAsset>(
            "Texture",
            textureToken,
            selected => Replace(null, selected, null)
        );
        content.AddAssetReference<SpriteAtlas2DAsset>(
            "Atlas",
            atlasToken,
            selected => Replace(selected, null, null)
        );
        if (atlas is { isMissing: false })
        {
            if (atlas.regions.Length == 0)
                content.AddLabel("Open the Atlas, add slices, then Save to publish its sprites.");
            else
                content.AddView<Control>(submit => CreateRegionPicker(
                    atlas,
                    regionID,
                    id => submit(() => Replace(atlasToken, null, id))
                ));
        }
        if (atlasToken is not null || textureToken is not null || sprite.regionId.isValid)
            content.AddButton("Clear Sprite", () => Replace(null, null, null));
        if ((atlasToken is not null && atlas is not { isMissing: false })
            || (textureToken is not null && texture is not { isMissing: false }))
            content.AddLabel("Missing sprite source · its reference is preserved until you replace or clear it.");
        else if (atlas is not null && sprite.regionId.isValid && !atlas.TryGetRegion(sprite.regionId, out _))
            content.AddLabel("Missing region · restore it in the Atlas, or choose a replacement.");
        else if (!sprite.isAssigned)
            content.AddLabel("Choose a source. Sprite renderers can also use a procedural shape.");
        if (sprite.isAssigned)
            content.AddView<Control>(_ => m_thumbnails.CreateThumbnail(
                m_previews,
                m_controls,
                () => sprite,
                88
            ));
        return true;

        void Replace(
            string? nextAtlas,
            string? nextTexture,
            string? nextRegion
        ) => setValue(JsonSerializer.Serialize(new
        {
            atlas = nextAtlas,
            texture = nextTexture,
            regionId = new { value = nextRegion }
        }));
    }

    private static Control CreateRegionPicker(
        SpriteAtlas2DAsset atlas,
        string? regionID,
        Action<string?> changed
    ) {
        RegionChoice[] regions = [
            new(null, "None"),
            ..atlas.regions.Select(region => new RegionChoice(
                region.id.value,
                string.IsNullOrWhiteSpace(region.name) ? "Unnamed sprite" : region.name
            ))
        ];
        var search = new TextBox { PlaceholderText = "Search sprites…" };
        var picker = new ComboBox
        {
            ItemsSource = regions,
            SelectedItem = regions.FirstOrDefault(choice => choice.id == regionID),
            PlaceholderText = "Choose a sprite"
        };
        bool filtering = false;
        search.TextChanged += (
            _,
            _
        ) =>
        {
            var selected = picker.SelectedItem as RegionChoice;
            filtering = true;
            RegionChoice[] matches = regions.Where(choice => choice.id is null
                || choice == selected
                || choice.label.Contains(search.Text ?? string.Empty, StringComparison.OrdinalIgnoreCase)).ToArray();
            picker.ItemsSource = matches;
            picker.SelectedItem = selected;
            filtering = false;
        };
        picker.SelectionChanged += (
            _,
            _
        ) =>
        {
            if (!filtering && picker.SelectedItem is RegionChoice choice && choice.id != regionID)
                changed(choice.id);
        };
        return new StackPanel { Spacing = 4, Children = { search, picker } };
    }

    private static string? ReadToken(
        JsonElement value,
        string name
    ) => value.TryGetProperty(name, out JsonElement token) && token.ValueKind == JsonValueKind.String
        ? token.GetString()
        : null;

    private static TAsset? Load<TAsset>(string? token) where TAsset : AssetObject
        => token?.Split('/') is ["asset", var id, _]
            && Guid.TryParse(id, out Guid assetID)
            && Assets.TryLoad(assetID, out TAsset? asset)
            ? asset
            : null;

    private sealed record RegionChoice(
        string? id,
        string label
    ) {
        public override string ToString() => label;
    }
}

/// <summary>
/// Presents the selected source and region on sprite renderers.
/// </summary>
/// <param name="thumbnails">
/// Mounted sprite thumbnail factory.
/// </param>
/// <param name="previews">
/// Session-owned offscreen rendering service.
/// </param>
/// <param name="controls">
/// Factory for the current presentation's preview surfaces.
/// </param>
[EditorPropertyDrawer(typeof(SpriteRenderer2D), "sprite")]
public sealed class SpriteRendererReferenceDrawer(
    Rendering2DSpritePreviewModule thumbnails,
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : SpriteReferencePropertyDrawer(thumbnails, previews, controls);

/// <summary>
/// Presents the selected source and region on sprite masks.
/// </summary>
/// <param name="thumbnails">
/// Mounted sprite thumbnail factory.
/// </param>
/// <param name="previews">
/// Session-owned offscreen rendering service.
/// </param>
/// <param name="controls">
/// Factory for the current presentation's preview surfaces.
/// </param>
[EditorPropertyDrawer(typeof(SpriteMask2D), "sprite")]
public sealed class SpriteMaskReferenceDrawer(
    Rendering2DSpritePreviewModule thumbnails,
    IEditorPreviewService previews,
    AvaloniaPreviewControls controls
) : SpriteReferencePropertyDrawer(thumbnails, previews, controls);
