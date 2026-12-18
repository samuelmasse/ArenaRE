namespace ArenaRE;

/// <summary>Resolves and initializes user-owned ArenaRE directories under <c>Documents/My Games/ArenaRE</c>.</summary>
[App]
public class AppUserPaths
{
    private readonly string rootDirectory;

    /// <summary>Gets the root user data directory (<c>Documents/My Games/ArenaRE</c>).</summary>
    public string RootDirectory => rootDirectory;
    /// <summary>Gets the drop-in Arena game data directory (<c>Documents/My Games/ArenaRE/GameData</c>).</summary>
    public string GameDataDirectory => Path.Combine(rootDirectory, "GameData");
    /// <summary>Gets the savegame directory (<c>Documents/My Games/ArenaRE/Saves</c>).</summary>
    public string SavesDirectory => Path.Combine(rootDirectory, "Saves");
    /// <summary>Gets the persisted window placement file path (<c>Documents/My Games/ArenaRE/window.toml</c>).</summary>
    public string WindowPlacementPath => Path.Combine(rootDirectory, "window.toml");

    /// <summary>Resolves the active user directory root for the current user account.</summary>
    public AppUserPaths() : this(ResolveDefaultRoot()) { }

    private AppUserPaths(string rootDirectory) => this.rootDirectory = rootDirectory;

    /// <summary>Creates an isolated user paths root at <paramref name="rootDirectory"/>.</summary>
    public static AppUserPaths ForDirectory(string rootDirectory) => new(rootDirectory);

    /// <summary>Creates the ArenaRE root, <c>GameData/</c>, and <c>Saves/</c> directories if they do not exist.</summary>
    public void EnsureDirectories()
    {
        Directory.CreateDirectory(rootDirectory);
        Directory.CreateDirectory(GameDataDirectory);
        Directory.CreateDirectory(SavesDirectory);
    }

    private static string ResolveDefaultRoot()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        if (string.IsNullOrWhiteSpace(docs))
            docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return Path.Combine(docs, "My Games", "ArenaRE");
    }
}
