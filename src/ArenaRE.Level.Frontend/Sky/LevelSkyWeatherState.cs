namespace ArenaRE;

/// <summary>Active precipitation particle arrays, RNG, tick accumulator, and band speeds.</summary>
public struct LevelSkyWeatherState
{
    /// <summary>60 wind-slanted raindrop particles.</summary>
    public RainDropState[] RainDrops;
    /// <summary>100 drifting snowflake particles.</summary>
    public SnowFlakeState[] SnowFlakes;
    /// <summary>RNG driving precipitation respawns, snow drift flips, and lightning rolls.</summary>
    public ArenaRng WeatherRng;
    /// <summary>Last weather code initialized into the particle pools.</summary>
    public byte InitializedWeatherCode;
    /// <summary>Whether rain particles have been stepped since initialization.</summary>
    public bool HasSteppedRain;
    /// <summary>Whether snow particles have been stepped since initialization.</summary>
    public bool HasSteppedSnow;
    /// <summary>Fixed-step PIT tick accumulator in seconds.</summary>
    public double WeatherTickAccumulator;
    /// <summary>Depth-band fall speeds for rain and snow.</summary>
    public LevelSkyPrecipSpeeds Speeds;
}
