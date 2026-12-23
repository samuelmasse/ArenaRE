namespace ArenaRE;

/// <summary>Describes an active text-entry prompt bound to the shared retro on-screen virtual keyboard.</summary>
public readonly record struct ModernTextInputTarget(
    string Title,
    Func<string> GetText,
    Action<char> AppendChar,
    Action Backspace,
    Action Clear,
    Action Confirm,
    Action Cancel,
    Action? Randomize);

/// <summary>
/// Data model and gamepad/mouse controller for the shared retro on-screen virtual keyboard
/// mounted automatically over active text-entry screens when a controller is in use.
/// </summary>
[App]
public class ModernVirtualKeyboardData(AppModernControls modernControls, RootUiCursor uiCursor)
{
    /// <summary>Number of character rows on the virtual keyboard.</summary>
    public const int CharRows = 4;
    /// <summary>Number of character columns per row on the virtual keyboard.</summary>
    public const int CharCols = 10;
    /// <summary>Number of action buttons on the bottom utility row.</summary>
    public const int ActionCols = 6;

    private static readonly string[] LowerRows =
    [
        "1234567890",
        "qwertyuiop",
        "asdfghjkl-",
        "zxcvbnm'./",
    ];

    private static readonly string[] UpperRows =
    [
        "1234567890",
        "QWERTYUIOP",
        "ASDFGHJKL-",
        "ZXCVBNM'./",
    ];

    private static readonly string[] ActionLabels = ["SHIFT", "SPACE", "BKSP", "CLEAR", "DONE", "CANCEL"];

    private KeyboardSnap snap;
    private TargetHolder holder;

    /// <summary>Gets whether the virtual keyboard is actively open and owning menu navigation.</summary>
    public bool IsOpen => snap.IsOpen;
    /// <summary>Gets the active prompt heading.</summary>
    public string Title => holder.HasTarget ? holder.Target.Title : string.Empty;
    /// <summary>Gets the live text preview string with caret.</summary>
    public string PreviewText => holder.HasTarget ? $"{holder.Target.GetText()}_" : string.Empty;
    /// <summary>Gets whether uppercase characters are currently active.</summary>
    public bool IsUppercase => snap.CapsLock || snap.ShiftOnce;
    /// <summary>Gets whether Caps Lock is latched.</summary>
    public bool IsCapsLock => snap.CapsLock;
    /// <summary>Gets whether the active target supports a random-name shortcut.</summary>
    public bool HasRandomize => holder.HasTarget && holder.Target.Randomize != null;
    /// <summary>Gets the focused virtual keyboard row (0..CharRows).</summary>
    public int FocusRow => snap.FocusRow;
    /// <summary>Gets the focused virtual keyboard column.</summary>
    public int FocusCol => snap.FocusCol;
    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;

    /// <summary>Gets the display label for character key (<paramref name="row"/>, <paramref name="col"/>).</summary>
    public string GetCharLabel(int row, int col)
    {
        if ((uint)row >= (uint)CharRows || (uint)col >= (uint)CharCols)
            return string.Empty;

        var rows = IsUppercase ? UpperRows : LowerRows;
        return rows[row][col].ToString();
    }

    /// <summary>Gets the display label for utility action column <paramref name="col"/>.</summary>
    public string GetActionLabel(int col)
    {
        if (col == 0)
            return snap.CapsLock ? "CAPS*" : (snap.ShiftOnce ? "SHIFT" : "abc");

        return (uint)col < (uint)ActionLabels.Length ? ActionLabels[col] : string.Empty;
    }

    /// <summary>Updates virtual keyboard visibility from the active text target and polls gamepad input.</summary>
    public bool Update(bool hasTarget, in ModernTextInputTarget target, bool pollInput)
    {
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad
            || uiCursor.IsHiddenByGamepad;

        if (!hasTarget)
        {
            Close();
            return false;
        }

        var shouldShow = snap.IsGamepadActive || snap.PinnedOpen;

        if (!shouldShow)
        {
            snap.IsOpen = false;
            holder = default;
            return false;
        }

        if (!snap.IsOpen || !string.Equals(holder.Target.Title, target.Title, StringComparison.Ordinal))
        {
            snap.FocusRow = 1;
            snap.FocusCol = 0;
            snap.CapsLock = false;
            snap.ShiftOnce = string.IsNullOrEmpty(target.GetText());
        }

        holder = new() { HasTarget = true, Target = target };
        snap.IsOpen = true;

        if (pollInput)
            PollControls();

        return snap.IsOpen;
    }

    /// <summary>Toggles manual on-screen keyboard visibility for mouse-only text entry.</summary>
    public void TogglePinned() => snap.PinnedOpen = !snap.PinnedOpen;

    /// <summary>Presses character key (<paramref name="row"/>, <paramref name="col"/>).</summary>
    public void PressChar(int row, int col)
    {
        if (!holder.HasTarget || (uint)row >= (uint)CharRows || (uint)col >= (uint)CharCols)
            return;

        snap.FocusRow = row;
        snap.FocusCol = col;
        var rows = IsUppercase ? UpperRows : LowerRows;
        var ch = rows[row][col];
        holder.Target.AppendChar(ch);

        if (char.IsLetter(ch) && !snap.CapsLock)
            snap.ShiftOnce = false;
    }

    /// <summary>Presses utility action button <paramref name="col"/> (0=Shift..5=Cancel).</summary>
    public void PressAction(int col)
    {
        if (!holder.HasTarget)
            return;

        snap.FocusRow = CharRows;
        snap.FocusCol = Math.Clamp(col, 0, ActionCols - 1);

        switch (col)
        {
            case 0: ToggleShift(); break;
            case 1: AppendSpace(); break;
            case 2: TriggerBackspace(); break;
            case 3:
                holder.Target.Clear();
                snap.ShiftOnce = true;
                break;
            case 4:
                holder.Target.Confirm();
                break;
            case 5:
                holder.Target.Cancel();
                break;
        }
    }

    /// <summary>Triggers the target's optional random-name generator.</summary>
    public void PressRandomize()
    {
        if (holder.HasTarget)
            holder.Target.Randomize?.Invoke();
    }

    /// <summary>Closes and resets the virtual keyboard state.</summary>
    public void Close()
    {
        snap.IsOpen = false;
        snap.PinnedOpen = false;
        holder = default;
    }

    private void PollControls()
    {
        if (!holder.HasTarget)
            return;

        if (modernControls.MenuCancel.WasPressed)
        {
            holder.Target.Cancel();
            return;
        }

        if (modernControls.MenuStart.WasPressed)
        {
            holder.Target.Confirm();
            return;
        }

        if (modernControls.MenuSecondary.WasPressed)
        {
            TriggerBackspace();
            return;
        }

        if (modernControls.MenuTertiary.WasPressed)
        {
            if (holder.Target.Randomize != null)
                holder.Target.Randomize();
            else AppendSpace();

            return;
        }

        if (modernControls.MenuTabPrev.WasPressed || modernControls.MenuTabNext.WasPressed)
            ToggleShift();

        StepNavigation(modernControls.MenuNavigate.DigitalStep);

        if (modernControls.MenuConfirm.WasPressed)
        {
            if (snap.FocusRow < CharRows)
                PressChar(snap.FocusRow, snap.FocusCol);
            else PressAction(snap.FocusCol);
        }
    }

    private void StepNavigation(Vec2i step)
    {
        if (step.Y != 0)
        {
            var prevRow = snap.FocusRow;
            snap.FocusRow = (snap.FocusRow + step.Y + CharRows + 1) % (CharRows + 1);

            if (snap.FocusRow == CharRows && prevRow < CharRows)
                snap.FocusCol = Math.Clamp((snap.FocusCol * ActionCols) / CharCols, 0, ActionCols - 1);
            else if (snap.FocusRow < CharRows && prevRow == CharRows)
                snap.FocusCol = Math.Clamp((snap.FocusCol * CharCols) / ActionCols, 0, CharCols - 1);
        }

        if (step.X != 0)
        {
            var cols = snap.FocusRow < CharRows ? CharCols : ActionCols;
            snap.FocusCol = (snap.FocusCol + step.X + cols) % cols;
        }
    }

    private void ToggleShift()
    {
        if (!snap.ShiftOnce && !snap.CapsLock)
            snap.ShiftOnce = true;
        else if (snap.ShiftOnce && !snap.CapsLock)
            snap.CapsLock = true;
        else
        {
            snap.ShiftOnce = false;
            snap.CapsLock = false;
        }
    }

    private void AppendSpace()
    {
        holder.Target.AppendChar(' ');

        if (!snap.CapsLock)
            snap.ShiftOnce = true;
    }

    private void TriggerBackspace()
    {
        holder.Target.Backspace();

        if (!snap.CapsLock && string.IsNullOrEmpty(holder.Target.GetText()))
            snap.ShiftOnce = true;
    }

    private struct KeyboardSnap
    {
        public int FocusRow;
        public int FocusCol;
        public bool IsOpen;
        public bool PinnedOpen;
        public bool IsGamepadActive;
        public bool ShiftOnce;
        public bool CapsLock;
    }

    private struct TargetHolder
    {
        public bool HasTarget;
        public ModernTextInputTarget Target;
    }
}
