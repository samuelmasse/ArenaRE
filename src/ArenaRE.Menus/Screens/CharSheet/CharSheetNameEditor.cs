namespace ArenaRE;

/// <summary>Handles inline Page 1 character name editing input and caret blink timing.</summary>
public static class CharSheetNameEditor
{
    private const double BlinkHalfPeriodSeconds = 0.35;

    /// <summary>Starts editing <paramref name="currentName"/> with the caret at the end.</summary>
    public static CharSheetNameEditState Begin(string currentName) => new()
    {
        IsEditing = true,
        DraftName = currentName,
        CaretPos = currentName.Length,
        BlinkTimer = 0.0,
        CursorBlinkOn = true,
    };

    /// <summary>Advances the caret blink timer by <paramref name="delta"/> seconds.</summary>
    public static void UpdateBlink(double delta, ref CharSheetNameEditState edit)
    {
        edit.BlinkTimer += delta;

        if (edit.BlinkTimer >= BlinkHalfPeriodSeconds)
        {
            edit.BlinkTimer -= BlinkHalfPeriodSeconds;
            edit.CursorBlinkOn = !edit.CursorBlinkOn;
        }
    }

    /// <summary>Applies navigation, deletion, and ASCII character entry to <paramref name="edit"/>.</summary>
    public static void ApplyKeyEdits(RootKeyboard keyboard, ref CharSheetNameEditState edit)
    {
        var draft = edit.DraftName ?? string.Empty;
        var caret = Math.Clamp(edit.CaretPos, 0, draft.Length);

        if (keyboard.IsKeyPressedRepeated(Keys.Left) && caret > 0)
            caret--;
        else if (keyboard.IsKeyPressedRepeated(Keys.Right) && caret < draft.Length)
            caret++;
        else if (keyboard.IsKeyPressed(Keys.Home))
            caret = 0;
        else if (keyboard.IsKeyPressed(Keys.End))
            caret = draft.Length;
        else if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && caret > 0)
        {
            draft = draft.Remove(caret - 1, 1);
            caret--;
        }
        else if (keyboard.IsKeyPressedRepeated(Keys.Delete) && caret < draft.Length)
        {
            draft = draft.Remove(caret, 1);
        }

        for (var i = 0; i < keyboard.Text.Count; i++)
        {
            var rune = keyboard.Text[i];

            if (rune.Value is >= 32 and <= 126 && draft.Length < CharSheetLayout.MaxCharacterNameChars)
            {
                draft = draft.Insert(caret, ((char)rune.Value).ToString());
                caret++;
            }
        }

        edit.DraftName = draft;
        edit.CaretPos = caret;
    }
}
