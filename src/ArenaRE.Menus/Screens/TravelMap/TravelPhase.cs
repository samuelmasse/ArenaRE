namespace ArenaRE;

/// <summary>Active sub-screen or modal phase of the Tamriel fast-travel map.</summary>
public enum TravelPhase
{
    /// <summary>Tamriel continent world map showing all 9 provinces.</summary>
    WorldMap = 0,
    /// <summary>Selected province map with settlements, discovered dungeons, and MAPBTNS bar.</summary>
    ProvinceMap = 1,
    /// <summary>Find-location text input modal over the province map.</summary>
    SearchInput = 2,
    /// <summary>Scrollable visible-location picker opened when Find has no match.</summary>
    SearchList = 3,
    /// <summary>Parchment Journey Summary modal dissolved over the province map.</summary>
    JourneySummary = 4,
    /// <summary>Yes/No warning prompt when attempting to travel while diseased, poisoned, or cursed.</summary>
    UnwellConfirm = 5,
    /// <summary>Overland travel map screen with animated horse graphic.</summary>
    Traveling = 6,
    /// <summary>Arrival notice modal displayed over the world map.</summary>
    ArrivalNotice = 7,
    /// <summary>Main-quest dungeon splash screen with centered lore caption.</summary>
    DungeonSplash = 8,
    /// <summary>Pre-flight guard or already-here refusal notice.</summary>
    RefusalNotice = 9,
}
