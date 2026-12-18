namespace ArenaRE;

/// <summary>Mutable mounted scope handles and interior music track owned by <see cref="AppWorldLifecycle"/>.</summary>
public struct AppLifecycleRuntimeState
{
    /// <summary>Currently mounted playthrough world scope.</summary>
    public WorldScope? ActiveWorld;

    /// <summary>Currently mounted level scope.</summary>
    public LevelScope? ActiveLevel;

    /// <summary>Rolled interior XMI music track for the currently mounted building interior.</summary>
    public string? ActiveInteriorMusicTrack;
}
