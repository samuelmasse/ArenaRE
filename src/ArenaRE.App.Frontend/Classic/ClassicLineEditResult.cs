namespace ArenaRE;

/// <summary>Input outcome returned by <see cref="ClassicLineEdit.PollKeyboard"/>.</summary>
public enum ClassicLineEditResult
{
    /// <summary>No submit, cancel, or text modification occurred this tick.</summary>
    None = 0,

    /// <summary>The text buffer or caret position changed.</summary>
    Changed = 1,

    /// <summary>The user confirmed input with Enter.</summary>
    Submitted = 2,

    /// <summary>The user cancelled input with Escape.</summary>
    Cancelled = 3,
}
