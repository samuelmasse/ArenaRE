namespace ArenaRE;

/// <summary>Procedural quest description word tables and status labels unpacked from the executable.</summary>
public readonly record struct MacroWordTables(
    string DsFormatString,
    string DsSkipMarker,
    string[] CityStatusWords,
    QuestWordTable AdvWords,
    QuestWordTable AdjWords,
    QuestWordTable DesWords,
    QuestWordTable PreWords,
    QuestWordTable SufWords);
