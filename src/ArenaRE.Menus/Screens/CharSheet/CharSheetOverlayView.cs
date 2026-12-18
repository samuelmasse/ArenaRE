namespace ArenaRE;

/// <summary>Lower-left panel lines, modal notice, confirmation menu, and quest lines for character sheet rendering.</summary>
public readonly record struct CharSheetOverlayView(
    IReadOnlyList<string>? PanelLines,
    byte PanelFirstLineColor,
    byte PanelBodyColor,
    string? ModalMessage,
    string? ConfirmPrompt,
    IReadOnlyList<string>? ConfirmOptions,
    IReadOnlyList<CharSheetQuestLine>? QuestLines);
