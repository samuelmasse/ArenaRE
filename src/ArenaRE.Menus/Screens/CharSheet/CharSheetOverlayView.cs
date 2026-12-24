namespace ArenaRE;

/// <summary>Lower-left panel lines, modal notice, confirmation menu, and quest lines for character sheet rendering.</summary>
public readonly record struct CharSheetOverlayView(
    CharSheetPanelView Panel,
    string? ModalMessage,
    byte ModalTextColor,
    bool ModalIsSpecialItemPopup,
    string? ConfirmPrompt,
    IReadOnlyList<string>? ConfirmOptions,
    Vec2i ConfirmOpenedCursorPos,
    IReadOnlyList<CharSheetQuestLine>? QuestLines);
