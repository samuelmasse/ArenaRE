namespace ArenaRE;

/// <summary>Modal notice text, search query/list scroll, arrival text, and dungeon splash caption state.</summary>
public struct TravelModalState
{
    /// <summary>Active notice, guard refusal, journey summary, or unwell confirmation message text.</summary>
    public string NoticeText;
    /// <summary>Whether dismissing the notice returns immediately to the active level.</summary>
    public bool NoticeReturnsToLevel;
    /// <summary>Arrival notice scroll text shown when paused on <see cref="TravelPhase.ArrivalNotice"/>.</summary>
    public string ArrivalText;
    /// <summary>Main-quest dungeon splash image filename.</summary>
    public string SplashImageName;
    /// <summary>Centered caption lines displayed over the main-quest dungeon splash screen.</summary>
    public string[] SplashLines;
    /// <summary>Current Find-location text query.</summary>
    public string SearchQuery;
    /// <summary>Top scroll index in the fallback visible-location picker.</summary>
    public int SearchListScroll;
    /// <summary>Selected row index in the fallback visible-location picker.</summary>
    public int SearchListSelected;
}
