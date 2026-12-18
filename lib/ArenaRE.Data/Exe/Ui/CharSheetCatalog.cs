namespace ArenaRE;

/// <summary>All character sheet screen messages unpacked from the executable.</summary>
public readonly record struct CharSheetCatalog(
    CharSheetMessages Messages,
    CharSheetExtraMessages Extra);
