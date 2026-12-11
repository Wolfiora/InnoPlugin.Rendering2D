using System;
using System.Collections.Generic;
using System.Linq;
using InnoEngine.Input;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D.Core;

internal static class ViewContentInput2D
{
    internal static void Route(
        ViewContentContext context,
        IReadOnlyList<DrawItem2D> draws
    ) {
        var targets = new List<IViewPointerTarget>();
        var seen = new HashSet<IViewPointerTarget>(ReferenceEqualityComparer.Instance);
        for (int index = draws.Count - 1; index >= 0; index--)
        {
            if (draws[index].pointerTarget is { } target && seen.Add(target))
            {
                targets.Add(target);
            }
        }
        if (targets.Count == 0)
        {
            return;
        }

        RenderOutputInput input = context.input;
        if (!input.interactionEnabled)
        {
            foreach (IViewPointerTarget target in targets)
            {
                target.SetKeyboardFocus(false);
                target.Advance(RenderOutputInput.suspended, default, context.frameIndex);
            }
            return;
        }

        Vector2 position = default;
        IViewPointerTarget? pointer = targets.Find(static target => target.hasPointerCapture);
        if (pointer is not null)
        {
            _ = pointer.TryHit(context.view, input, out position);
        }
        else if (input.pointerInside)
        {
            pointer = targets.Find(target => target.TryHit(context.view, input, out position));
        }
        if (input.buttonsPressed.Count > 0)
        {
            foreach (IViewPointerTarget target in targets)
            {
                target.SetKeyboardFocus(ReferenceEquals(target, pointer));
            }
        }

        IViewPointerTarget? keyboard = targets.Find(static target => target.hasKeyboardFocus);
        foreach (IViewPointerTarget target in targets)
        {
            bool hasPointer = ReferenceEquals(target, pointer);
            bool hasKeyboard = ReferenceEquals(target, keyboard);
            RenderOutputInput routed = (hasPointer, hasKeyboard) switch
            {
                (true, true) => input,
                (true, false) => PointerInput(input),
                (false, true) => KeyboardInput(input),
                _ => RenderOutputInput.empty
            };
            target.Advance(routed, hasPointer ? position : default, context.frameIndex);
        }
    }

    private static RenderOutputInput PointerInput(RenderOutputInput input)
    {
        InputSnapshot source = input.snapshot;
        return new RenderOutputInput(
            input.pointerPosition,
            input.pointerInside,
            new InputSnapshot(
                source.frameIndex,
                mouseButtonsPressed: source.mouseButtonsPressed,
                mouseButtonsReleased: source.mouseButtonsReleased,
                mousePosition: source.mousePosition,
                mouseDelta: source.mouseDelta,
                scrollDelta: source.scrollDelta,
                modifiers: source.modifiers,
                changes: source.changes.Where(static change => IsPointerChange(change.kind) || change.kind == InputChangeKind.FocusLost)
            )
        );
    }

    private static RenderOutputInput KeyboardInput(RenderOutputInput input)
    {
        InputSnapshot source = input.snapshot;
        return new RenderOutputInput(
            default,
            false,
            new InputSnapshot(
                source.frameIndex,
                keysPressed: source.keysPressed,
                keysReleased: source.keysReleased,
                modifiers: source.modifiers,
                textInput: source.textInput,
                changes: source.changes.Where(static change => !IsPointerChange(change.kind)),
                composition: source.composition
            )
        );
    }

    private static bool IsPointerChange(InputChangeKind kind)
        => kind is InputChangeKind.PointerMoved
           or InputChangeKind.ButtonPressed
           or InputChangeKind.ButtonReleased
           or InputChangeKind.Scrolled;
}
