namespace ArenaRE;

/// <summary>Shared keyboard line-editing, caret-blink, and hotkey helpers for character creation.</summary>
internal static class CharCreationInputHelper
{
    public const int MaxCharacterNameLength = 18;
    private const double CaretBlinkHalfPeriodSeconds = 0.28;

    /// <summary>Applies cursor navigation, deletion, and printable ASCII typing to <paramref name="value"/>.</summary>
    public static bool ApplyLineEditInput(RootKeyboard keyboard, ref string value, ref int caret, int maxLength)
    {
        caret = Math.Clamp(caret, 0, value.Length);
        var changed = ApplyCaretNavigation(keyboard, value.Length, ref caret);

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && caret > 0)
        {
            value = value.Remove(caret - 1, 1);
            caret--;
            changed = true;
        }
        else if (keyboard.IsKeyPressedRepeated(Keys.Delete) && caret < value.Length)
        {
            value = value.Remove(caret, 1);
            changed = true;
        }

        for (var i = 0; i < keyboard.Text.Count; i++)
        {
            var rune = keyboard.Text[i];

            if (rune.Value is >= 32 and <= 126 && value.Length < maxLength)
            {
                value = value.Insert(caret, ((char)rune.Value).ToString());
                caret++;
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Advances the blinking text caret timer.</summary>
    public static void UpdateCaretBlink(ref CharCreationEditState edit, double delta)
    {
        edit.CaretBlinkTimer += Math.Max(0.0, delta);

        if (edit.CaretBlinkTimer >= CaretBlinkHalfPeriodSeconds)
        {
            edit.CaretBlinkTimer -= CaretBlinkHalfPeriodSeconds;
            edit.CaretVisible = !edit.CaretVisible;
        }
    }

    /// <summary>Resets the blinking text caret to visible immediately after editing.</summary>
    public static void ResetCaretBlink(ref CharCreationEditState edit)
    {
        edit.CaretVisible = true;
        edit.CaretBlinkTimer = 0.0;
    }

    /// <summary>Tests whether the ASCII letter key corresponding to <paramref name="hotkey"/> was pressed this frame.</summary>
    public static bool IsCharHotkeyPressed(RootKeyboard keyboard, char hotkey)
    {
        var upper = char.ToUpperInvariant(hotkey);

        if (upper is < 'A' or > 'Z')
            return false;

        return keyboard.IsKeyPressed(Keys.A + (upper - 'A'));
    }

    private static bool ApplyCaretNavigation(RootKeyboard keyboard, int length, ref int caret)
    {
        if (keyboard.IsKeyPressedRepeated(Keys.Left) && caret > 0)
        {
            caret--;
            return true;
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Right) && caret < length)
        {
            caret++;
            return true;
        }

        if (keyboard.IsKeyPressed(Keys.Home) && caret != 0)
        {
            caret = 0;
            return true;
        }

        if (keyboard.IsKeyPressed(Keys.End) && caret != length)
        {
            caret = length;
            return true;
        }

        return false;
    }
}
