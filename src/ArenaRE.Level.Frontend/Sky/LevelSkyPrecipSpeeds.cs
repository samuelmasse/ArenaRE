namespace ArenaRE;

/// <summary>Depth-band vertical fall speeds for rain streaks and drifting snowflakes.</summary>
public struct LevelSkyPrecipSpeeds
{
    /// <summary>Slow distant raindrop fall speed.</summary>
    public ushort RainSpeedSlow;
    /// <summary>Medium raindrop fall speed.</summary>
    public ushort RainSpeedMid;
    /// <summary>Fast foreground raindrop fall speed.</summary>
    public ushort RainSpeedFast;
    /// <summary>Slow distant snowflake fall speed.</summary>
    public ushort SnowSpeedSlow;
    /// <summary>Medium snowflake fall speed.</summary>
    public ushort SnowSpeedMid;
    /// <summary>Fast foreground snowflake fall speed.</summary>
    public ushort SnowSpeedFast;
}
