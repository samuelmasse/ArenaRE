namespace ArenaRE;

/// <summary>High-level active gameplay area classification.</summary>
public enum ArenaAreaKind
{
    /// <summary>Outdoor city, town, or village.</summary>
    City = 0,
    /// <summary>Outdoor streaming wilderness blocks.</summary>
    Wilderness = 1,
    /// <summary>Imperial Dungeons tutorial start dungeon.</summary>
    StartDungeon = 2,
    /// <summary>Procedural or main-quest dungeon.</summary>
    Dungeon = 3,
    /// <summary>3D building interior entered from a city or wilderness.</summary>
    Interior = 4,
}
