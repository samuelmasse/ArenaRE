namespace ArenaRE;

/// <summary>Parsed snapshot of a DOS Arena SAVEGAME.00..09 + SAVEENGN.00..09 slot and optional companion files.</summary>
public readonly record struct DosSaveSnapshot(
    int SlotIndex,
    string SlotName,
    DosSaveScreenData Screen,
    DosSaveLevelPlanes Planes,
    DosSaveRuntimeBlocks Blocks,
    DosCompanionFiles? Companions);
