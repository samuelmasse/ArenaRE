namespace ArenaRE;

/// <summary>Resolves and initializes user-owned ArenaRE directories under <c>Documents/My Games/ArenaRE</c>.</summary>
[App]
public class AppUserPaths
{
    private readonly GameUserPaths paths;

    /// <summary>Gets the root user data directory (<c>Documents/My Games/ArenaRE</c>).</summary>
    public string RootDirectory => paths.RootDirectory;
    /// <summary>Gets the drop-in Arena game data directory (<c>Documents/My Games/ArenaRE/GameData</c>).</summary>
    public string GameDataDirectory => paths.Resolve("GameData");
    /// <summary>Gets the savegame directory (<c>Documents/My Games/ArenaRE/Saves</c>).</summary>
    public string SavesDirectory => paths.SavesDirectory;
    /// <summary>Gets the persisted window configuration file path (<c>Documents/My Games/ArenaRE/Window.toml</c>).</summary>
    public string WindowConfigPath => paths.WindowConfigPath;
    /// <summary>Gets the persisted controls configuration file path (<c>Documents/My Games/ArenaRE/Controls.toml</c>).</summary>
    public string ControlsConfigPath => paths.ControlsConfigPath;

    /// <summary>Resolves the active user directory root for the current user account.</summary>
    public AppUserPaths() => paths = new("ArenaRE");

    private AppUserPaths(GameUserPaths paths) => this.paths = paths;

    /// <summary>Creates an isolated user paths root at <paramref name="rootDirectory"/>.</summary>
    public static AppUserPaths ForDirectory(string rootDirectory) => new(GameUserPaths.FromRoot(rootDirectory));

    /// <summary>Creates the ArenaRE root, <c>GameData/</c>, and <c>Saves/</c> directories if they do not exist.</summary>
    public void EnsureDirectories()
    {
        paths.EnsureCreated();
        Directory.CreateDirectory(GameDataDirectory);
        Directory.CreateDirectory(SavesDirectory);
    }
}
