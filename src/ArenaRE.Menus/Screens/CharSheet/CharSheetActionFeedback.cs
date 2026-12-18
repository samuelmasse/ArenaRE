namespace ArenaRE;

/// <summary>Result panel message emitted by a Character Sheet Page 2 item or spell action.</summary>
public readonly record struct CharSheetActionFeedback(
    bool HasMessage,
    string? Line1,
    string? Line2,
    byte FirstColor,
    byte BodyColor)
{
    /// <summary>Empty feedback clearing the lower-left info panel.</summary>
    public static CharSheetActionFeedback Clear => new(false, null, null, 0, 0);

    /// <summary>Creates a single-line feedback message.</summary>
    public static CharSheetActionFeedback Single(string line, byte firstColor, byte bodyColor) =>
        new(true, line, null, firstColor, bodyColor);

    /// <summary>Creates a two-line feedback message.</summary>
    public static CharSheetActionFeedback Pair(string line1, string line2, byte firstColor, byte bodyColor) =>
        new(true, line1, line2, firstColor, bodyColor);
}
