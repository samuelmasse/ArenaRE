namespace ArenaRE;

/// <summary>Lower-left info panel lines and foreground colors for Character Sheet Page 2 rendering.</summary>
public readonly record struct CharSheetPanelView(
    IReadOnlyList<string>? Lines,
    byte FirstLineColor,
    byte BodyColor);
