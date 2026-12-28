namespace ArenaRE;

/// <summary>Application-scope startup flow and classic detail-delay overrides.</summary>
[App]
public record AppLaunchConfig
{
    /// <summary>Gets whether startup skips the intro sequence and opens the Title Menu directly.</summary>
    [ConfigOption("Skip the intro sequence and open the Title Menu directly.")]
    public bool SkipIntro { get; init; }

    /// <summary>Gets whether startup fast-starts a default Hero directly into the Imperial Dungeon.</summary>
    [ConfigOption("Fast-start a default Hero directly into the Imperial Dungeon.")]
    public bool QuickStart { get; init; }

    /// <summary>Gets the initial per-frame classic detail delay (0..9).</summary>
    [ConfigOption("Initial per-frame classic detail delay (0..9).", Alias = "-e", ValidValuesHint = "0..9")]
    public int FrameDelay { get; init; }
}
