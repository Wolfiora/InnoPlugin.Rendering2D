using System;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Animation;

public sealed class SpriteClipEdit : ISerializable
{
    [SerializableProperty]
    public Guid documentID { get; set; }

    /// <summary>
    /// Gets or sets the embedded clip ID. An empty ID edits a standalone clip document.
    /// </summary>
    [SerializableProperty]
    public Guid clipID { get; set; }

    [SerializableProperty]
    public SpriteClipEditKind kind { get; set; }

    [SerializableProperty]
    public int frameCount { get; set; }

    [SerializableProperty]
    public int sampleRate { get; set; }

    [SerializableProperty]
    public bool loop { get; set; }

    [SerializableProperty]
    public int frame { get; set; }

    [SerializableProperty]
    public Guid spriteID { get; set; }

    [SerializableProperty]
    public Guid keyID { get; set; }
}

public enum SpriteClipEditKind
{
    Settings,
    SetKey,
    MoveKey,
    DeleteKey
}
