namespace ArenaRE;

/// <summary>Decoded random encounter, city guard, or quest ambush roll emitted by the level clock.</summary>
public readonly record struct RolledEncounterInfo(
    int TableRow,
    int EntryIndex,
    byte Count,
    byte CreatureType,
    byte Level,
    bool IsQuestAmbush,
    int AmbushTextId,
    int JagarWarningTextId);
