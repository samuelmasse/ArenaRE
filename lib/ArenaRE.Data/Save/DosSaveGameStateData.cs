namespace ArenaRE;

/// <summary>Complete structured representation of the decrypted 0x0E4F-byte DOS SAVEENGN game-state block.</summary>
public readonly record struct DosSaveGameStateData(
    DosSavePlayerData Player,
    DosSaveClockFlagsData ClockFlags,
    DosSaveGeographyData Geography,
    DosSaveGeographyExtraData GeographyExtra,
    DosSaveQuestData Quests,
    DosSaveLocationExtra LocationExtra,
    DosSaveRawQuests RawQuests,
    DosSaveRuntimeMeta RuntimeMeta);
