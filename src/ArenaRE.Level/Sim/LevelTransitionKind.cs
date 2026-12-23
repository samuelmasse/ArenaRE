namespace ArenaRE;

/// <summary>Result returned when the player interacts with a tile, stair, exit, or *MENU trigger.</summary>
public enum LevelTransitionKind
{
    /// <summary>No transition requested.</summary>
    None = 0,
    /// <summary>Ascend stairs to the previous dungeon floor.</summary>
    StairsUp = 1,
    /// <summary>Descend stairs to the next dungeon floor.</summary>
    StairsDown = 2,
    /// <summary>Escape the opening Imperial Dungeons (START.MIF) to the player's home city.</summary>
    ExitToOverworld = 3,
    /// <summary>Enter a 3D building interior (.MIF) via a *MENU doorway.</summary>
    EnterBuilding = 4,
    /// <summary>Exit a 3D building interior or wilderness dungeon back to saved outdoor coordinates.</summary>
    ExitBuilding = 5,
    /// <summary>Open the Tamriel Travel Map when exiting a standard or main-quest dungeon on floor 0.</summary>
    OpenTravelMap = 6,
    /// <summary>Leave a city through a city gate into the surrounding wilderness.</summary>
    EnterWilderness = 7,
    /// <summary>Re-enter the city from the wilderness through the city gate.</summary>
    EnterCityFromWild = 8,
    /// <summary>Open a shop, tavern, temple, Mages Guild, or palace service screen inside a 3D interior.</summary>
    OpenShopService = 9,
    /// <summary>Enter a procedural wilderness dungeon from a wilderness *MENU doorway trigger.</summary>
    EnterWildDungeon = 10,
    /// <summary>Interact with a provincial palace ruler inside a 3D palace interior.</summary>
    PalaceAudience = 11,
    /// <summary>Enter the Imperial Palace final audience cutscene (MORPH.FLC + JAGAR.FLC -> IMPPAL.MIF).</summary>
    EnterImperialPalace = 12,
    /// <summary>Enter a procedural wilderness dungeon via a wilderness entrance flat (clears viewport before fade).</summary>
    EnterWildDungeonFromFlat = 13,
}
