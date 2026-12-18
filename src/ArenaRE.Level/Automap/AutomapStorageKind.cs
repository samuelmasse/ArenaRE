namespace ArenaRE;

/// <summary>Automap storage classification determining whether notes and visibility grids persist to saves.</summary>
public enum AutomapStorageKind : ushort
{
    /// <summary>Not persisted to save archives (building interiors and wilderness blocks).</summary>
    None = 0,

    /// <summary>City automap: full reveal on open with persisted notes.</summary>
    City = 1,

    /// <summary>Dungeon or starting dungeon automap: visibility grid and notes persisted.</summary>
    Dungeon = 2,
}
