using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Interactions;
using InnoEngine.Assets;

namespace Inno.Plugin.Rendering2D.Animation;

[EditorAction(
    EditSpriteAnimatorAction.ID,
    transactional = true,
    description = "Edits an open sprite animator controller without saving the source."
)]
public sealed class EditSpriteAnimatorAction(IEditorDocumentService documents) : EditorArgumentAction<SpriteAnimatorEdit>
{
    public const string ID = "rendering2d.animation/edit-animator";

    protected override EditorActionResult Execute(EditorActionArgumentContext<SpriteAnimatorEdit> action)
    {
        SpriteAnimatorEdit edit = action.argument;
        EditorDocumentContext? document = AnimationDocuments.FindController(documents, edit.documentID);
        if (document is null)
        {
            return Invalid("Open an Animator Controller before editing it.");
        }

        bool unified = AnimationDocuments.IsUnified(document);
        SpriteAnimatorController2D controller = AnimationDocuments.Read<SpriteAnimatorController2D>(document);
        string historyName;
        switch (edit.kind)
        {
            case SpriteAnimatorEditKind.AddState:
                if (!float.IsFinite(edit.x) || !float.IsFinite(edit.y))
                {
                    return Invalid("Choose a valid position for the state.");
                }
                var added = new SpriteAnimatorState2D
                {
                    name = string.IsNullOrWhiteSpace(edit.name) ? "New State" : edit.name.Trim(),
                    x = edit.x,
                    y = edit.y
                };
                controller.states = [.. controller.states, added];
                if (controller.defaultState == Guid.Empty)
                {
                    controller.defaultState = added.id;
                }
                historyName = "Add Animator State";
                break;

            case SpriteAnimatorEditKind.RenameState:
                if (!controller.TryGetState(edit.stateID, out var selected) || string.IsNullOrWhiteSpace(edit.name))
                {
                    return Invalid("Choose a state and enter its new name.");
                }
                ReplaceState(controller, selected with { name = edit.name.Trim() });
                historyName = "Rename Animator State";
                break;

            case SpriteAnimatorEditKind.SetDefaultState:
                if (!controller.TryGetState(edit.stateID, out _))
                {
                    return Invalid("Choose an existing state.");
                }
                controller.defaultState = edit.stateID;
                historyName = "Set Default State";
                break;

            case SpriteAnimatorEditKind.AssignMotion:
                if (!controller.TryGetState(edit.stateID, out var motionState))
                {
                    return Invalid("Choose an existing state.");
                }
                if (unified)
                {
                    if (edit.motionID != Guid.Empty
                        && !controller.TryGetClip(edit.motionID, out _) && controller.FindBlendTree(edit.motionID) is null
                    ) {
                        return Invalid("Choose a clip or Blend Tree in this Animation.");
                    }
                    ReplaceState(controller, motionState with { motionID = edit.motionID, motion = null });
                }
                else
                {
                    SpriteClip2D? motion = null;
                    if (edit.motionID != Guid.Empty
                        && (!Assets.TryLoad(edit.motionID, out motion) || motion is not { isMissing: false })
                    ) {
                        return Invalid("Choose an existing Animation Clip.");
                    }
                    ReplaceState(controller, motionState with { motion = motion });
                }
                historyName = "Assign State Motion";
                break;

            case SpriteAnimatorEditKind.AddBoolean:
            case SpriteAnimatorEditKind.AddFloat:
                string parameterName = edit.name.Trim();
                bool isFloat = edit.kind == SpriteAnimatorEditKind.AddFloat;
                if (parameterName.Length == 0 || controller.parameters.Any(parameter => parameter.name == parameterName)
                    || (isFloat && !float.IsFinite(edit.floatValue))
                ) {
                    return Invalid("Enter a unique parameter name and a valid initial value.");
                }
                controller.parameters =
                [
                    .. controller.parameters,
                    new SpriteAnimatorParameter2D()
                    {
                        name = parameterName,
                        defaultValue = edit.value,
                        isFloat = isFloat,
                        defaultFloat = isFloat ? edit.floatValue : 0f
                    }
                ];
                historyName = "Add Animator Parameter";
                break;

            case SpriteAnimatorEditKind.AddTransition:
            case SpriteAnimatorEditKind.EditTransition:
                if (!WriteTransition(controller, edit))
                {
                    return Invalid("Choose valid states, boolean conditions, and nonnegative transition timing.");
                }
                historyName = edit.kind == SpriteAnimatorEditKind.AddTransition ? "Add Animator Transition" : "Edit Animator Transition";
                break;

            case SpriteAnimatorEditKind.DeleteTransition:
                if (edit.transitionID == Guid.Empty || !controller.transitions.Any(transition => transition.id == edit.transitionID))
                {
                    return Invalid("Choose an existing transition.");
                }
                controller.transitions = controller.transitions.Where(transition => transition.id != edit.transitionID).ToArray();
                historyName = "Delete Animator Transition";
                break;

            case SpriteAnimatorEditKind.DeleteState:
                if (!controller.TryGetState(edit.stateID, out _))
                {
                    return Invalid("Choose an existing state.");
                }
                controller.states = controller.states.Where(state => state.id != edit.stateID).ToArray();
                controller.transitions = controller.transitions
                    .Where(transition => transition.from != edit.stateID && transition.to != edit.stateID)
                    .ToArray();
                if (controller.defaultState == edit.stateID)
                {
                    controller.defaultState = controller.states.FirstOrDefault().id;
                }
                historyName = "Delete Animator State";
                break;

            case SpriteAnimatorEditKind.MoveStates:
                if (!MoveStates(controller, edit.positions))
                {
                    return Invalid("Choose existing states and valid positions.");
                }
                historyName = "Move Animator States";
                break;

            case SpriteAnimatorEditKind.AddClip:
            case SpriteAnimatorEditKind.RenameClip:
            case SpriteAnimatorEditKind.DeleteClip:
                if (!unified || !EditClip(controller, edit, out historyName))
                {
                    return Invalid("Choose an available clip name or an unused clip in this Animation.");
                }
                break;

            case SpriteAnimatorEditKind.AddBlendTree:
            case SpriteAnimatorEditKind.EditBlendTree:
            case SpriteAnimatorEditKind.DeleteBlendTree:
                if (!unified || !EditBlendTree(controller, edit, out historyName))
                {
                    return Invalid("Choose a Blend Tree with a float parameter and clips at distinct, finite thresholds.");
                }
                break;

            default:
                return Invalid("The controller edit kind is not supported.");
        }
        action.cancellationToken.ThrowIfCancellationRequested();
        AnimationDocuments.Record(documents, action.history, document, historyName, controller);
        return EditorActionResult.Success();
    }

    private static bool WriteTransition(
        SpriteAnimatorController2D controller,
        SpriteAnimatorEdit edit
    ) {
        bool adding = edit.kind == SpriteAnimatorEditKind.AddTransition;
        SpriteAnimatorTransition2D transition = adding
                                                ? new SpriteAnimatorTransition2D { from = edit.stateID, to = edit.destinationID }
                                                : controller.transitions.FirstOrDefault(candidate => candidate.id == edit.transitionID);
        SpriteAnimatorCondition2D[] conditions = edit.conditions ?? (edit.parameterID == Guid.Empty
            ? transition.conditions ?? []
            : [new SpriteAnimatorCondition2D { parameter = edit.parameterID, value = edit.value }]);
        if (transition.id == Guid.Empty || transition.from == transition.to || !controller.TryGetState(transition.to, out _)
            || (transition.from != Guid.Empty && !controller.TryGetState(transition.from, out _))
            || conditions.Any(condition => (
                condition.parameter == Guid.Empty
                || !controller.parameters.Any(parameter => parameter.id == condition.parameter && !parameter.isFloat)
            ))
            || conditions.Select(condition => condition.parameter).Distinct().Count() != conditions.Length
            || (edit.hasExitTime && (!float.IsFinite(edit.exitTime) || edit.exitTime < 0))
            || !float.IsFinite(edit.durationSeconds) || edit.durationSeconds < 0
        ) {
            return false;
        }
        transition = transition with
        {
            hasExitTime = edit.hasExitTime,
            exitTime = edit.hasExitTime ? edit.exitTime : 1f,
            durationSeconds = edit.durationSeconds,
            conditions = conditions
        };
        controller.transitions = adding
            ? [.. controller.transitions, transition]
            : controller.transitions.Select(candidate => candidate.id == transition.id ? transition : candidate).ToArray();
        return true;
    }

    private static bool MoveStates(
        SpriteAnimatorController2D controller,
        SpriteAnimatorStatePositionEdit[] positions
    ) {
        if (positions.Length == 0 || positions.Select(position => position.stateID).Distinct().Count() != positions.Length
            || positions.Any(position => (
                !float.IsFinite(position.x) || !float.IsFinite(position.y)
                || !controller.TryGetState(position.stateID, out _)
            ))
        ) {
            return false;
        }
        Dictionary<Guid, SpriteAnimatorStatePositionEdit> byID = positions.ToDictionary(position => position.stateID);
        controller.states = controller.states.Select(state => (
            byID.TryGetValue(state.id, out var position)
            ? state with { x = position.x, y = position.y }
            : state
        )).ToArray();
        return true;
    }

    private static bool EditClip(
        SpriteAnimatorController2D controller,
        SpriteAnimatorEdit edit,
        out string historyName
    ) {
        historyName = string.Empty;
        if (edit.kind == SpriteAnimatorEditKind.AddClip)
        {
            string name = edit.name.Trim();
            if (name.Length == 0 || controller.clips.Any(clip => clip.name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
            controller.clips = [.. controller.clips, new SpriteAnimationClip2D { name = name, frameCount = 24 }];
            historyName = "Add Animation Clip";
            return true;
        }
        if (!controller.TryGetClip(edit.motionID, out SpriteAnimationClip2D? selected) || selected is null)
        {
            return false;
        }
        if (edit.kind == SpriteAnimatorEditKind.RenameClip)
        {
            string name = edit.name.Trim();
            if (name.Length == 0 || controller.clips.Any(clip => (
                clip.id != selected.id
                && clip.name.Equals(name, StringComparison.OrdinalIgnoreCase)
            ))
            ) {
                return false;
            }
            selected.name = name;
            historyName = "Rename Animation Clip";
            return true;
        }
        if (controller.states.Any(state => state.motionID == selected.id)
            || controller.blendTrees.Any(tree => tree.children.Any(child => child.clipID == selected.id))
        ) {
            return false;
        }
        controller.clips = controller.clips.Where(clip => clip.id != selected.id).ToArray();
        historyName = "Delete Animation Clip";
        return true;
    }

    private static bool EditBlendTree(
        SpriteAnimatorController2D controller,
        SpriteAnimatorEdit edit,
        out string historyName
    ) {
        historyName = string.Empty;
        bool adding = edit.kind == SpriteAnimatorEditKind.AddBlendTree;
        SpriteBlendTree2D? tree = adding ? new SpriteBlendTree2D() : controller.FindBlendTree(edit.motionID);
        if (tree is null)
        {
            return false;
        }
        if (edit.kind == SpriteAnimatorEditKind.DeleteBlendTree)
        {
            if (controller.states.Any(state => state.motionID == tree.id))
            {
                return false;
            }
            controller.blendTrees = controller.blendTrees.Where(candidate => candidate.id != tree.id).ToArray();
            historyName = "Delete Blend Tree";
            return true;
        }
        string name = edit.name.Trim();
        if (name.Length == 0 || !controller.parameters.Any(parameter => parameter.id == edit.parameterID && parameter.isFloat)
            || controller.blendTrees.Any(candidate => (
                candidate.id != tree.id
                && candidate.name.Equals(name, StringComparison.OrdinalIgnoreCase)
            ))
            || edit.blendChildren.Any(child => !float.IsFinite(child.threshold) || !controller.TryGetClip(child.clipID, out _))
            || edit.blendChildren.Select(child => child.threshold).Distinct().Count() != edit.blendChildren.Length
        ) {
            return false;
        }
        tree.name = name;
        tree.parameterID = edit.parameterID;
        tree.children = edit.blendChildren.OrderBy(child => child.threshold).ToArray();
        if (adding)
        {
            controller.blendTrees = [.. controller.blendTrees, tree];
        }
        historyName = adding ? "Add Blend Tree" : "Edit Blend Tree";
        return true;
    }

    private static void ReplaceState(
        SpriteAnimatorController2D controller,
        SpriteAnimatorState2D state
    ) => controller.states = controller.states.Select(old => old.id == state.id ? state : old).ToArray();

    private static EditorActionResult Invalid(string message)
        => EditorActionResult.Failure(EditorActionStatus.InvalidArguments, message);
}
