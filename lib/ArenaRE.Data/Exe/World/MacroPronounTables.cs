namespace ArenaRE;

/// <summary>Pronoun, compass direction, settlement kind, and connector strings unpacked from the executable.</summary>
public readonly record struct MacroPronounTables(
    string[] PronounsSubject,
    string[] PronounsObject,
    string[] PronounsPossessive,
    string[] CompassDirections,
    string[] SettlementKindNames,
    string DungeonConnector);
