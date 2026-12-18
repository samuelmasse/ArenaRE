namespace ArenaRE;

/// <summary>Pure keyboard polling helpers for <see cref="ClassicLineEdit"/>.</summary>
public static class ClassicLineEditKeys
{
    /// <summary>Polls <paramref name="keyboard"/> and applies edits to <paramref name="edit"/>.</summary>
    public static ClassicLineEditResult PollKeyboard(ClassicLineEdit edit, RootKeyboard keyboard)
    {
        edit.StepBlink();

        if (keyboard.IsKeyPressed(Keys.Escape))
        {
            if (edit.EscExits)
                return ClassicLineEditResult.Cancelled;

            if (edit.Length > 0)
            {
                edit.Clear();
                return ClassicLineEditResult.Changed;
            }

            return ClassicLineEditResult.Cancelled;
        }

        if (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter))
            return ClassicLineEditResult.Submitted;

        var changed = PollNavigationKeys(edit, keyboard);

        if (keyboard.Text.Count > 0)
        {
            for (var i = 0; i < keyboard.Text.Count; i++)
            {
                var rune = keyboard.Text[i];

                if (rune.Value is >= 32 and <= 126)
                    changed |= edit.TryInsertChar((char)rune.Value);
            }
        }
        else changed |= PollKeyInputFallback(edit, keyboard);

        return changed ? ClassicLineEditResult.Changed : ClassicLineEditResult.None;
    }

    private static bool PollNavigationKeys(ClassicLineEdit edit, RootKeyboard keyboard)
    {
        var changed = false;

        if (keyboard.IsKeyPressedRepeated(Keys.Left))
            changed |= edit.MoveLeft();

        if (keyboard.IsKeyPressedRepeated(Keys.Right))
            changed |= edit.MoveRight();

        if (keyboard.IsKeyPressed(Keys.Home))
            changed |= edit.MoveHome();

        if (keyboard.IsKeyPressed(Keys.End))
            changed |= edit.MoveEnd();

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace))
            changed |= edit.Backspace();

        if (keyboard.IsKeyPressedRepeated(Keys.Delete))
            changed |= edit.Delete();

        return changed;
    }

    private static bool PollKeyInputFallback(ClassicLineEdit edit, RootKeyboard keyboard)
    {
        if (edit.Length >= edit.MaxLength)
            return false;

        var changed = false;

        for (var d = 0; d < 10; d++)
        {
            if (keyboard.IsKeyPressed(Keys.D0 + d) || keyboard.IsKeyPressed(Keys.Keypad0 + d))
                changed |= edit.TryInsertChar((char)('0' + d));
        }

        if (edit.DigitsOnly)
            return changed;

        var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);

        for (var c = 0; c < 26; c++)
        {
            if (keyboard.IsKeyPressed(Keys.A + c))
                changed |= edit.TryInsertChar((char)((shift ? 'A' : 'a') + c));
        }

        if (keyboard.IsKeyPressed(Keys.Space))
            changed |= edit.TryInsertChar(' ');

        if (keyboard.IsKeyPressed(Keys.Minus))
            changed |= edit.TryInsertChar(shift ? '_' : '-');

        return changed;
    }
}
