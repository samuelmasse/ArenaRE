namespace ArenaRE;

/// <summary>Normalized startup options derived from <see cref="RootGameDataConfig"/> and <see cref="AppLaunchConfig"/>.</summary>
[App]
public class AppLaunchOptions(RootGameDataConfig gameData, AppLaunchConfig launch)
{
    /// <summary>Gets the explicitly requested Arena installation directory passed via <c>--game-data</c>, if any.</summary>
    public string? GameDirectory => string.IsNullOrWhiteSpace(gameData.GameData) ? null : gameData.GameData;

    /// <summary>Gets whether startup should skip the intro sequence and open the Title Menu directly.</summary>
    public bool SkipIntro => launch.SkipIntro;

    /// <summary>Gets whether startup should fast-start a default Hero directly into the Imperial Dungeon.</summary>
    public bool QuickStart => launch.QuickStart;

    /// <summary>Gets the initial per-frame detail delay (0..9) passed via <c>--frame-delay</c> or <c>-e</c>.</summary>
    public int InitialFrameDelay => Math.Clamp(launch.FrameDelay, 0, 9);
}
