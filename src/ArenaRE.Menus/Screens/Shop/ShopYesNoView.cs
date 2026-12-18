namespace ArenaRE;

/// <summary>Immutable view data for a Yes/No (or optional 3-choice) confirmation modal.</summary>
/// <param name="Title">Modal heading.</param>
/// <param name="Body">Body prompt text wrapped cleanly inside the dialog box.</param>
/// <param name="YesLabel">Primary confirm button label.</param>
/// <param name="NoLabel">Secondary decline button label.</param>
/// <param name="ThirdLabel">Optional third choice label.</param>
public readonly record struct ShopYesNoView(
    string Title,
    string Body,
    string YesLabel,
    string NoLabel,
    string? ThirdLabel);
