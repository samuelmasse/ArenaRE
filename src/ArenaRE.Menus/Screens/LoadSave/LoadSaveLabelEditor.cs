namespace ArenaRE;

/// <summary>Handles save-slot label text input, caret movement, and blink timing.</summary>
public static class LoadSaveLabelEditor
{
    private const int MaxSlotNameChars = DosSaveCodec.MaxSlotNameLength;
    private const double BlinkHalfPeriodSeconds = 0.35;

    /// <summary>Initializes an active label edit session from <paramref name="existingLabel"/>.</summary>
    public static LoadSaveEditState Begin(string existingLabel)
    {
        var initial = string.IsNullOrEmpty(existingLabel) ? "EMPTY" : existingLabel;
        return new()
        {
            EditingLabel = true,
            DraftLabel = initial.Length > MaxSlotNameChars ? initial[..MaxSlotNameChars] : initial,
            CaretPos = 0,
            BlinkTimer = 0.0,
            CursorBlinkOn = true,
        };
    }

    /// <summary>Advances caret blink timing while editing is active.</summary>
    public static void UpdateBlink(double delta, ref LoadSaveEditState edit)
    {
        if (!edit.EditingLabel)
            return;

        edit.BlinkTimer += delta;

        if (edit.BlinkTimer >= BlinkHalfPeriodSeconds)
        {
            edit.BlinkTimer -= BlinkHalfPeriodSeconds;
            edit.CursorBlinkOn = !edit.CursorBlinkOn;
        }
    }

    /// <summary>Applies navigation, deletion, and printable ASCII character input to <paramref name="edit"/>.</summary>
    public static void ApplyKeyEdits(RootKeyboard keyboard, ref LoadSaveEditState edit)
    {
        var draft = edit.DraftLabel ?? string.Empty;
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

            if (rune.Value is >= 32 and <= 126 && draft.Length < MaxSlotNameChars)
            {
                draft = draft.Insert(caret, ((char)rune.Value).ToString());
                caret++;
            }
        }

        edit.DraftLabel = draft;
        edit.CaretPos = caret;
    }

    /// <summary>Normalizes the final edited slot label to DOS 47-character bounds.</summary>
    public static string FinalizeLabel(in LoadSaveEditState edit)
    {
        var draft = edit.DraftLabel ?? string.Empty;
        var label = string.IsNullOrEmpty(draft) ? "EMPTY" : draft;
        return label.Length > MaxSlotNameChars ? label[..MaxSlotNameChars] : label;
    }
}
