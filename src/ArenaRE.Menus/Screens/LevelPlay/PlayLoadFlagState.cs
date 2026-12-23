namespace ArenaRE;

/// <summary>Next-load transition flags and most recently requested level transition.</summary>
public struct PlayLoadFlagState
{
    /// <summary>Whether the next <c>Load</c> skips area-arrival music.</summary>
    public bool SkipAreaArrivalMusicOnNextLoad;

    /// <summary>Whether the next <c>Load</c> skips palette fade-in (resuming from in-place overlay).</summary>
    public bool SkipFadeInOnNextLoad;

    /// <summary>Whether the next <c>Load</c> performs a 12-step restore fade-in over preserved pixels.</summary>
    public bool UseSlowFadeInOnNextLoad;

    /// <summary>Most recent level transition requested by doors, stairs, or Shift Gate.</summary>
    public LevelTransitionRequest? LastRequestedTransition;

    /// <summary>Whether deferred XP level-up checks are suppressed while inside an active civic interior.</summary>
    public bool IsInteriorLevelUpSuppressed;

    /// <summary>Whether the viewport currently holds only an unstepped initial preview frame.</summary>
    public bool HasPreviewOnlyFrame;
}
