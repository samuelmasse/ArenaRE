namespace ArenaRE;

/// <summary>Shared configuration schema registration for ArenaRE Release and <c>.Dev</c> launchers.</summary>
public static class ArenaLaunchRegistration
{
    /// <summary>Canonical game name for <c>Documents/My Games/ArenaRE</c>.</summary>
    public const string GameName = "ArenaRE";

    /// <summary>Environment variable prefix for ArenaRE configuration.</summary>
    public const string EnvPrefix = "ARENARE";

    /// <summary>CLI description shown in <c>--help</c>.</summary>
    public const string Description = "The Elder Scrolls: Arena CD-ROM v1.07 open-source reimplementation.";

    /// <summary>Registers all ArenaRE configuration records on <paramref name="builder"/>.</summary>
    public static void Configure(ConfigBuilder builder) =>
        builder
            .Add<RootGameDataConfig>()
            .Add<AppLaunchConfig>();

    /// <summary>Creates a standalone <see cref="ConfigBuilder"/> for headless harnesses.</summary>
    public static ConfigBuilder CreateBuilder()
    {
        var builder = new ConfigBuilder()
            .WithDescription(Description)
            .WithEnvPrefix(EnvPrefix)
            .Add<RootLaunchConfig>();
        Configure(builder);
        return builder;
    }
}
