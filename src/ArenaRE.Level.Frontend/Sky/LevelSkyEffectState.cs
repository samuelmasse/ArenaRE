namespace ArenaRE;

/// <summary>Shared level-scoped starfield pools, precipitation particles, lightning, and hurt-shake state.</summary>
[Level]
public class LevelSkyEffectState
{
    /// <summary>Preallocated starfield table, cluster pool, and star RNG.</summary>
    public LevelSkyStarData Stars;
    /// <summary>Active rain/snow particle pools, weather RNG, and fall speeds.</summary>
    public LevelSkyWeatherState Weather;
    /// <summary>Active thunderstorm lightning bolt state.</summary>
    public LevelSkyLightningState Lightning;
    /// <summary>Active hurt-display mode, roll shake, and cross-hatch state.</summary>
    public LevelSkyHurtState Hurt;

    /// <summary>Initializes preallocated starfield and precipitation pools with default band speeds.</summary>
    public LevelSkyEffectState()
    {
        Stars = new()
        {
            StarField = new StarEntry[LevelSkyConstants.StarFieldCount],
            StarClusters = new StarClusterPoint[LevelSkyConstants.StarClusterPoolCapacity],
            StarRng = new(),
        };
        Weather = new()
        {
            RainDrops = new RainDropState[LevelSkyConstants.RainParticleCount],
            SnowFlakes = new SnowFlakeState[LevelSkyConstants.SnowParticleCount],
            WeatherRng = new(),
            InitializedWeatherCode = 0xFF,
            Speeds = new()
            {
                RainSpeedSlow = 16,
                RainSpeedMid = 20,
                RainSpeedFast = 24,
                SnowSpeedSlow = 4,
                SnowSpeedMid = 6,
                SnowSpeedFast = 8,
            },
        };
        Lightning = new()
        {
            BoltFrameIndex = -1,
            RenderedBoltFrameIndex = -2,
        };
    }
}
