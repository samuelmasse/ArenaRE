namespace ArenaRE;

/// <summary>Canonical <c>Where is...</c> dialogue category indices for city and wilderness conversations.</summary>
public enum NpcWhereIsCategory
{
    /// <summary>0: Specific named Inn / Tavern picker.</summary>
    SpecificInn = 0,
    /// <summary>1: Specific named Temple picker.</summary>
    SpecificTemple = 1,
    /// <summary>2: Specific named Equipment Store picker.</summary>
    SpecificStore = 2,
    /// <summary>3: Mages Guild location (city-only).</summary>
    MagesGuild = 3,
    /// <summary>4: Royal or Imperial Palace location (city-only).</summary>
    Palace = 4,
    /// <summary>5: Nearest City Gate in cities, or blocked Work option in wilderness.</summary>
    CityGates = 5,
    /// <summary>6: Nearest Inn / Tavern.</summary>
    NearestInn = 6,
    /// <summary>7: Nearest Temple.</summary>
    NearestTemple = 7,
    /// <summary>8: Nearest Equipment Store in cities, or Nearest Dungeon in wilderness.</summary>
    NearestStoreOrDungeon = 8,
    /// <summary>9: Conditional 10th Main Quest dungeon entry.</summary>
    MainQuestPlace = 9,
}
