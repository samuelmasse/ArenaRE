namespace ArenaRE;

/// <summary>Typed read-only game tables and strings extracted at startup from a verified ACD.EXE.</summary>
public readonly record struct ExeDataCatalog(
    string BsaArchiveName,
    BsaEncryptionConfig BsaEncryption,
    TitleSequenceCatalog TitleSequence,
    ArenaTrigTables TrigTables,
    IReadOnlyList<string> FontNames,
    CharacterCatalog Characters,
    CalendarCatalog Calendar,
    ExeGameTables Tables);
