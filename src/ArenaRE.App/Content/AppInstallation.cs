namespace ArenaRE;

/// <summary>Discovers legal Elder Scrolls: Arena CD-ROM v1.07 installations across config, My Games, and Steam libraries.</summary>
[App]
public class AppInstallation(GameUserPaths userPaths, RootGameDataConfig gameData)
{
    /// <summary>Steam AppID for The Elder Scrolls: Arena.</summary>
    public const int SteamAppId = 1812290;

    /// <summary>Steam <c>steamapps/common</c> folder name for The Elder Scrolls: Arena.</summary>
    public const string SteamFolderName = "The Elder Scrolls Arena";

    /// <summary>Environment variable overriding the local Arena installation path.</summary>
    public const string EnvironmentVariableName = "ARENARE_GAME_DATA";

    /// <summary>Attempts to resolve a valid Arena installation directory containing <c>ACD.EXE</c> and <c>GLOBAL.BSA</c>.</summary>
    public bool TryResolveGameDirectory(out string gameDirectory, out string error) =>
        TryResolve(gameData.GameData, userPaths, out gameDirectory, out error);

    /// <summary>Attempts to discover a valid Arena installation from <paramref name="explicitGameData"/>, env, My Games, or Steam.</summary>
    public static bool TryDiscover(string? explicitGameData, out string gameDirectory, out string error)
    {
        var loaded = new ConfigBuilder()
            .WithEnvPrefix("ARENARE")
            .Add<RootGameDataConfig>()
            .Build([]);
        var effectiveExplicit = !string.IsNullOrWhiteSpace(explicitGameData)
            ? explicitGameData
            : loaded.ErrorMessage == null ? loaded.Get<RootGameDataConfig>().GameData : null;
        return TryResolve(effectiveExplicit, new GameUserPaths("ArenaRE"), out gameDirectory, out error);
    }

    /// <summary>Resolves a valid Arena installation directory in standard precedence order.</summary>
    public static bool TryResolve(
        string? explicitGameData,
        GameUserPaths userPaths,
        out string gameDirectory,
        out string error)
    {
        if (!string.IsNullOrWhiteSpace(explicitGameData))
        {
            if (TryResolveArenaSubdir(Path.GetFullPath(explicitGameData), out gameDirectory))
            {
                error = string.Empty;
                return true;
            }

            gameDirectory = string.Empty;
            error = $"Directory '{explicitGameData}' does not contain ACD.EXE and GLOBAL.BSA.";
            return false;
        }

        var resolved = SteamLibraryLocator.ResolveGameData(
            null,
            userPaths,
            SteamAppId,
            SteamFolderName,
            IsValidRootOrParent);

        if (resolved.Path != null && TryResolveArenaSubdir(resolved.Path, out gameDirectory))
        {
            error = string.Empty;
            return true;
        }

        gameDirectory = string.Empty;
        error = $"No Elder Scrolls: Arena installation found. Install The Elder Scrolls: Arena on Steam, "
            + $"copy the ARENA folder into '{userPaths.GameDataDirectory}', pass --game-data <path>, "
            + $"or set '{EnvironmentVariableName}'.";
        return false;
    }

    /// <summary>Returns whether <paramref name="directory"/> contains both <c>ACD.EXE</c> and <c>GLOBAL.BSA</c>.</summary>
    public static bool IsValidArenaDirectory(string directory) =>
        Directory.Exists(directory)
        && ArenaArchive.FindFileCaseInsensitive(directory, "ACD.EXE") != null
        && ArenaArchive.FindFileCaseInsensitive(directory, "GLOBAL.BSA") != null;

    private static bool IsValidRootOrParent(string directory) =>
        TryResolveArenaSubdir(directory, out _);

    private static bool TryResolveArenaSubdir(string directory, out string arenaDirectory)
    {
        if (IsValidArenaDirectory(directory))
        {
            arenaDirectory = Path.GetFullPath(directory);
            return true;
        }

        var nested = Path.Combine(directory, "ARENA");

        if (IsValidArenaDirectory(nested))
        {
            arenaDirectory = Path.GetFullPath(nested);
            return true;
        }

        arenaDirectory = string.Empty;
        return false;
    }
}
