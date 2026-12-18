namespace ArenaRE;

/// <summary>Outcome of executing an overland fast-travel journey and updating world geography.</summary>
/// <param name="TotalJourneyDays">Final elapsed travel days after jitter and Ranger reduction.</param>
/// <param name="FinalAnimFrame">Final cycling horse animation frame index.</param>
/// <param name="ShowDungeonSplash">Whether a main-quest dungeon splash screen should be presented before entering the level.</param>
/// <param name="SplashImageName">Optional dungeon splash image filename when <paramref name="ShowDungeonSplash"/> is true.</param>
/// <param name="SplashLines">Centered text lines rendered over the dungeon splash image.</param>
public readonly record struct TravelArrivalResult(
    int TotalJourneyDays,
    int FinalAnimFrame,
    bool ShowDungeonSplash,
    string SplashImageName,
    string[] SplashLines);
