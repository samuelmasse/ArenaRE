namespace ArenaRE;

/// <summary>Immutable view data for a Yes/No (or optional 3-choice) confirmation modal.</summary>
/// <param name="Title">Modal heading.</param>
/// <param name="Body">Body prompt text wrapped cleanly inside the dialog box.</param>
/// <param name="YesLabel">Primary confirm button label.</param>
/// <param name="NoLabel">Secondary decline button label.</param>
/// <param name="ThirdLabel">Optional third choice label.</param>
/// <param name="StripButtonsImage">Optional strip button image asset (<c>YESNO.IMG</c> or <c>NEWOLD.IMG</c>) when rendered inline.</param>
/// <param name="IsStackedQuestPrompt">Whether to render as a classic dark-marble stacked Yes/No prompt box.</param>
/// <param name="OpenedCursorPos">Raw cursor position recorded when the prompt opened.</param>
public readonly record struct ShopYesNoView(
    string Title,
    string Body,
    string YesLabel,
    string NoLabel,
    string? ThirdLabel,
    string? StripButtonsImage,
    bool IsStackedQuestPrompt,
    Vec2i OpenedCursorPos)
{
    /// <summary>Gets whether this modal renders inline inside the <c>MENUSCRN.IMG</c> bottom strip.</summary>
    public bool IsMenuScrnStrip => !string.IsNullOrEmpty(StripButtonsImage);
}
