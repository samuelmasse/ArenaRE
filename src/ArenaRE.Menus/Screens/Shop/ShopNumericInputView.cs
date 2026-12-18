namespace ArenaRE;

/// <summary>Immutable view data for a generic numeric input prompt modal.</summary>
/// <param name="Title">Modal heading.</param>
/// <param name="Prompt">Descriptive prompt shown above the input field.</param>
/// <param name="InputText">Current typed ASCII digits.</param>
/// <param name="Hint">Optional secondary hint line.</param>
/// <param name="IsDosMenuScrnPrompt">When true, renders directly inside <c>MENUSCRN.IMG</c>.</param>
public readonly record struct ShopNumericInputView(
    string Title,
    string Prompt,
    string InputText,
    string? Hint,
    bool IsDosMenuScrnPrompt);
