namespace ArenaRE;

/// <summary>Pure keyboard modifier, axis-priority, and hotkey edge-latch polling helpers.</summary>
public static class LevelInputKeyPollHelper
{
    /// <summary>Reads a 1D movement axis with classic opposing-key priority instead of canceling held opposites.</summary>
    public static float ReadAxisWithPriority(
        AxisAction action,
        bool contextActive,
        RootKeyboard? keyboard,
        bool positiveWins)
    {
        if (keyboard != null && contextActive)
        {
            var neg = false;
            var pos = false;
            var bindings = action.Definition.Bindings;

            for (var i = 0; i < bindings.Length; i++)
            {
                var steps = bindings[i].Steps;

                if (bindings[i].Kind != InputBindingKind.AxisComposite || steps.Length != 2)
                    continue;

                if (steps[0].Source == InputSourceKind.Key && keyboard.IsKeyDown((Keys)steps[0].Code))
                    neg = true;

                if (steps[1].Source == InputSourceKind.Key && keyboard.IsKeyDown((Keys)steps[1].Code))
                    pos = true;
            }

            if (neg && pos)
                return positiveWins ? 1f : -1f;
        }

        return action.Value;
    }

    /// <summary>Consumes a rising edge for <paramref name="action"/> tracked at latch bit <paramref name="bit"/>.</summary>
    public static bool TryConsumeHotkeyEdge(DigitalAction action, RootKeyboard? keyboard, int bit, ref uint latchedMask) =>
        TryConsumeHotkeyEdge(action, keyboard, bit, ref latchedMask, true);

    /// <summary>
    /// Consumes a rising edge for <paramref name="action"/> tracked at latch bit <paramref name="bit"/>,
    /// clearing the latch on release only when <paramref name="allowClearLatch"/> is true.
    /// </summary>
    public static bool TryConsumeHotkeyEdge(
        DigitalAction action, RootKeyboard? keyboard, int bit, ref uint latchedMask, bool allowClearLatch)
    {
        var mask = 1u << bit;

        if (!IsActionDown(action, keyboard))
        {
            if (allowClearLatch)
                latchedMask &= ~mask;

            return (latchedMask & mask) == 0u && action.WasPressed;
        }

        if ((latchedMask & mask) != 0u)
            return false;

        latchedMask |= mask;
        return true;
    }

    /// <summary>Sets latch bit <paramref name="bit"/> when <paramref name="action"/> is currently held.</summary>
    public static void LatchIfDown(DigitalAction action, RootKeyboard? keyboard, int bit, ref uint latchedMask)
    {
        if (IsActionDown(action, keyboard))
            latchedMask |= 1u << bit;
    }

    /// <summary>Clears latch bit <paramref name="bit"/> when <paramref name="action"/> is no longer held.</summary>
    public static void ClearIfReleased(DigitalAction action, RootKeyboard? keyboard, int bit, ref uint latchedMask)
    {
        if (!IsActionDown(action, keyboard))
            latchedMask &= ~(1u << bit);
    }

    private static bool IsActionDown(DigitalAction action, RootKeyboard? keyboard)
    {
        if (action.IsDown)
            return true;

        if (keyboard == null)
            return false;

        var bindings = action.Definition.Bindings;
        var exactModifiers = action.Definition.Options.ModifierMatch == InputModifierMatch.Exact;
        var activeModifiers = ReadModifiers(keyboard);

        for (var i = 0; i < bindings.Length; i++)
        {
            var steps = bindings[i].Steps;

            if (steps.Length != 1 || steps[0].Source != InputSourceKind.Key)
                continue;

            var step = steps[0];

            if (!keyboard.IsKeyDown((Keys)step.Code))
                continue;

            if (exactModifiers)
            {
                if (activeModifiers == step.Modifiers)
                    return true;
            }
            else if ((activeModifiers & step.Modifiers) == step.Modifiers)
                return true;
        }

        return false;
    }

    private static InputModifierMask ReadModifiers(RootKeyboard keyboard)
    {
        var mask = InputModifierMask.None;

        if (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift))
            mask |= InputModifierMask.Shift;

        if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl))
            mask |= InputModifierMask.Control;

        if (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt))
            mask |= InputModifierMask.Alt;

        if (keyboard.IsKeyDown(Keys.LeftSuper) || keyboard.IsKeyDown(Keys.RightSuper))
            mask |= InputModifierMask.Super;

        return mask;
    }
}
