namespace ArenaRE;

/// <summary>Primary character sheet status and item interaction messages unpacked from the executable.</summary>
public readonly record struct CharSheetMessages(
    string SpendRemainingText,
    string ThiefClassName,
    string CantUseFormat,
    string DropItemConfirmFormat,
    string DropLostPrompt,
    string NoRoomToDrop,
    string AccessoryClashFormat,
    string CantUseHere);
