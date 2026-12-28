namespace ArenaRE;

/// <summary>Handles game-file polling, directory launch, and automatic boot once Arena files appear.</summary>
[App]
public class AppMissingGameFilesController(
    GameUserPaths userPaths,
    AppLaunchOptions options,
    AppInstallation installation,
    AppArenaContent content,
    AppAssetCache assets,
    AppStart start)
{
    private const double PollIntervalSeconds = 1.0;
    private const string SteamStoreUrl = "https://store.steampowered.com/app/1812290";

    private double pollTimer;
    private string status = "Watching My Games and Steam — copy Arena files to launch automatically.";

    /// <summary>Gets the directory where users can place Arena game data.</summary>
    public string GameDataDirectory => userPaths.GameDataDirectory;

    /// <summary>Gets any explicit command-line game directory override.</summary>
    public string? RequestedDirectory => options.GameDirectory;

    /// <summary>Gets the live status text shown in the setup panel.</summary>
    public string Status => status;

    /// <summary>Ensures user directories exist and resets the polling timer.</summary>
    public void Reset()
    {
        userPaths.EnsureCreated();
        Directory.CreateDirectory(userPaths.GameDataDirectory);
        pollTimer = 0.0;
    }

    /// <summary>Advances periodic background scanning for Arena installations.</summary>
    public void UpdatePoll(double delta)
    {
        pollTimer += delta;

        if (pollTimer < PollIntervalSeconds)
            return;

        pollTimer = 0.0;
        TryScanAndLaunch(false);
    }

    /// <summary>Opens the My Games ArenaRE GameData directory in the OS file manager.</summary>
    public void OpenGameDataFolder()
    {
        userPaths.EnsureCreated();
        Directory.CreateDirectory(userPaths.GameDataDirectory);
        LaunchExternal(userPaths.GameDataDirectory);
        status = "Opened My Games/ArenaRE/GameData — copy ACD.EXE and GLOBAL.BSA here.";
    }

    /// <summary>Opens the free Elder Scrolls: Arena Steam store page in the OS browser.</summary>
    public void OpenSteam()
    {
        LaunchExternal(SteamStoreUrl);
        status = "Opened Steam store — ArenaRE will detect the install automatically.";
    }

    /// <summary>Attempts to locate and load Arena files, entering the title flow on success.</summary>
    public void TryScanAndLaunch(bool manual)
    {
        if (!installation.TryResolveGameDirectory(out var gameDir, out var resolveError))
        {
            if (manual)
                status = resolveError;

            return;
        }

        if (!content.TryLoad(gameDir, out var loadError))
        {
            if (manual)
                status = loadError;

            return;
        }

        assets.WarmCoreAssets();
        start.EnterTitleFlow();
    }

    private static void LaunchExternal(string target)
    {
        var startInfo = OperatingSystem.IsWindows()
            ? new ProcessStartInfo(target) { UseShellExecute = true }
            : OperatingSystem.IsMacOS()
                ? new ProcessStartInfo("open", target) { UseShellExecute = false }
                : new ProcessStartInfo("xdg-open", target) { UseShellExecute = false };

        using var process = Process.Start(startInfo);
    }
}
