namespace ArenaRE;

/// <summary>Immutable view data for a Yes/No (or optional 3-choice) confirmation modal.</summary>
/// <param name="Title">Modal heading.</param>
/// <param name="Body">Body prompt text wrapped cleanly inside the dialog box.</param>
/// <param name="YesLabel">Primary confirm button label.</param>
/// <param name="NoLabel">Secondary decline button label.</param>
/// <param name="ThirdLabel">Optional third choice label.</param>
/// <param name="IsMenuScrnStrip">Whether to render inline on <c>MENUSCRN.IMG</c> with <c>YESNO.IMG</c> buttons.</param>
/// <param name="IsStackedQuestPrompt">Whether to render as a classic dark-marble stacked Yes/No prompt box.</param>
/// <param name="OpenedCursorPos">Raw cursor position recorded when the prompt opened.</param>
public readonly record struct ShopYesNoView(
    string Title,
    string Body,
    string YesLabel,
    string NoLabel,
    string? ThirdLabel,
    bool IsMenuScrnStrip,
    bool IsStackedQuestPrompt,
    Vec2i OpenedCursorPos);
