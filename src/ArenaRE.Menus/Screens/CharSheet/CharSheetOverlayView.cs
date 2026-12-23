namespace ArenaRE;

/// <summary>Lower-left panel lines, modal notice, confirmation menu, and quest lines for character sheet rendering.</summary>
public readonly record struct CharSheetOverlayView(
    IReadOnlyList<string>? PanelLines,
    byte PanelFirstLineColor,
    byte PanelBodyColor,
    string? ModalMessage,
    byte ModalTextColor,
    string? ConfirmPrompt,
    IReadOnlyList<string>? ConfirmOptions,
    Vec2i ConfirmOpenedCursorPos,
    IReadOnlyList<CharSheetQuestLine>? QuestLines);
