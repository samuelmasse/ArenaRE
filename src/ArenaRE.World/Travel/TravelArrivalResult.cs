namespace ArenaRE;

/// <summary>An expired daily tavern errand notice triggered during an overland fast-travel day rollover.</summary>
/// <param name="AnimFrame">Active horse travel animation frame rendered behind the parchment popup.</param>
/// <param name="Text">Expanded and wrapped TEMPLATE.DAT expiration message text.</param>
public readonly record struct TravelExpiryNotice(int AnimFrame, string Text);

/// <summary>Outcome of executing an overland fast-travel journey and updating world geography.</summary>
/// <param name="TotalJourneyDays">Final elapsed travel days after jitter and Ranger reduction.</param>
/// <param name="FinalAnimFrame">Final cycling horse animation frame index.</param>
/// <param name="ShowDungeonSplash">Whether a main-quest dungeon splash screen should be presented before entering the level.</param>
/// <param name="SplashImageName">Optional dungeon splash image filename when <paramref name="ShowDungeonSplash"/> is true.</param>
/// <param name="SplashLines">Centered text lines rendered over the dungeon splash image.</param>
/// <param name="ExpiryNotices">Ordered daily quest expiration notices triggered during overland travel.</param>
public readonly record struct TravelArrivalResult(
    int TotalJourneyDays,
    int FinalAnimFrame,
    bool ShowDungeonSplash,
    string SplashImageName,
    string[] SplashLines,
    IReadOnlyList<TravelExpiryNotice> ExpiryNotices)
{
    /// <summary>Creates an arrival result with no overland quest-expiry notices.</summary>
    public TravelArrivalResult(
        int totalJourneyDays,
        int finalAnimFrame,
        bool showDungeonSplash,
        string splashImageName,
        string[] splashLines)
        : this(totalJourneyDays, finalAnimFrame, showDungeonSplash, splashImageName, splashLines, [])
    {
    }
}
