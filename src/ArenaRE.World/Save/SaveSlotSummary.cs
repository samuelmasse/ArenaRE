namespace ArenaRE;

/// <summary>Metadata for one of the 10 save slots shown on the Load/Save screen.</summary>
/// <param name="SlotIndex">0..9 save slot index.</param>
/// <param name="Label">Display label from NAMES.DAT.</param>
/// <param name="HasSaveData">Whether SAVEGAME.0x and SAVEENGN.0x exist for this slot.</param>
/// <param name="SourceDirectory">Directory containing this slot's files.</param>
public readonly record struct SaveSlotSummary(int SlotIndex, string Label, bool HasSaveData, string SourceDirectory);
