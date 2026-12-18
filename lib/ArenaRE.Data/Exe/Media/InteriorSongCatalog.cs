namespace ArenaRE;

/// <summary>Interior building soundtrack filenames unpacked from the Arena executable.</summary>
public readonly record struct InteriorSongCatalog(
    string Palace,
    string Temple,
    string Magic,
    string Equipment,
    string Tavern,
    string Sneaking,
    string Square,
    string Dungeon);
