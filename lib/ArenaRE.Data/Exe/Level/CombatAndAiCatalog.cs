namespace ArenaRE;

/// <summary>AI and combat lookup tables and messages unpacked from the Arena executable.</summary>
public readonly record struct CombatAndAiCatalog(
    string GuardMurderSoundFile,
    string GuardCallSoundFile,
    byte[] NpcSpellList,
    string SurrenderTemplate,
    string StealFailMessage,
    sbyte[] SpecialAttackChances,
    short[] AheadSquareOffsets,
    CombatMessagesAndTriggers CombatTriggers);
