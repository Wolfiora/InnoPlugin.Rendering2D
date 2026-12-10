using System;
using InnoEngine.Serialization;

namespace Inno.Plugin.Rendering2D.Animation;

public sealed class SpriteAnimatorEdit : ISerializable
{
    [SerializableProperty]
    public Guid documentID { get; set; }

    [SerializableProperty]
    public SpriteAnimatorEditKind kind { get; set; }

    [SerializableProperty]
    public string name { get; set; } = string.Empty;

    [SerializableProperty]
    public Guid stateID { get; set; }

    [SerializableProperty]
    public Guid motionID { get; set; }

    [SerializableProperty]
    public Guid destinationID { get; set; }

    [SerializableProperty]
    public Guid parameterID { get; set; }

    [SerializableProperty]
    public Guid transitionID { get; set; }

    [SerializableProperty]
    public bool value { get; set; }

    [SerializableProperty]
    public bool hasExitTime { get; set; }

    [SerializableProperty]
    public float exitTime { get; set; }

    [SerializableProperty]
    public float durationSeconds { get; set; }

    /// <summary>
    /// Gets or sets the replacement conditions. An empty array clears them.
    /// A null value keeps the existing conditions unless a single condition is specified through <see cref="parameterID"/>.
    /// </summary>
    [SerializableProperty]
    public SpriteAnimatorCondition2D[]? conditions { get; set; }

    [SerializableProperty]
    public float x { get; set; }

    [SerializableProperty]
    public float y { get; set; }

    [SerializableProperty]
    public float floatValue { get; set; }

    [SerializableProperty]
    public SpriteAnimatorStatePositionEdit[] positions
    {
        get;
        set => field = value ?? [];
    } = [];

    [SerializableProperty]
    public SpriteBlendChild2D[] blendChildren
    {
        get;
        set => field = value ?? [];
    } = [];
}

public enum SpriteAnimatorEditKind
{
    AddState,
    RenameState,
    SetDefaultState,
    AssignMotion,
    AddBoolean,
    AddTransition,
    DeleteTransition,
    AddClip,
    RenameClip,
    DeleteClip,
    AddFloat,
    MoveStates,
    EditTransition,
    DeleteState,
    AddBlendTree,
    EditBlendTree,
    DeleteBlendTree
}
