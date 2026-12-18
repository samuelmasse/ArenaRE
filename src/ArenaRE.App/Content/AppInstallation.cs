namespace ArenaRE;

/// <summary>Discovers legal Elder Scrolls: Arena CD-ROM v1.07 installations across CLI, My Games, and Steam libraries.</summary>
[App]
public class AppInstallation(AppUserPaths userPaths)
{
    /// <summary>Attempts to resolve a valid Arena installation directory containing <c>ACD.EXE</c> and <c>GLOBAL.BSA</c>.</summary>
    public bool TryResolveGameDirectory(AppLaunchOptions options, out string gameDirectory, out string error)
    {
        if (!string.IsNullOrWhiteSpace(options.GameDirectory))
            return TryValidateExplicitDirectory(options.GameDirectory, out gameDirectory, out error);

        foreach (var candidate in EnumerateSearchDirectories())
        {
            if (IsValidArenaDirectory(candidate))
            {
                gameDirectory = Path.GetFullPath(candidate);
                error = string.Empty;
                return true;
            }
        }

        gameDirectory = string.Empty;
        error = $"No Elder Scrolls: Arena installation found. Install The Elder Scrolls: Arena on Steam, " +
            $"set ARENADATA, copy the ARENA folder into '{userPaths.GameDataDirectory}', or pass --game-dir <path>.";
        return false;
    }

    /// <summary>Returns whether <paramref name="directory"/> contains both <c>ACD.EXE</c> and <c>GLOBAL.BSA</c>.</summary>
    public static bool IsValidArenaDirectory(string directory) =>
        Directory.Exists(directory)
        && ArenaArchive.FindFileCaseInsensitive(directory, "ACD.EXE") != null
        && ArenaArchive.FindFileCaseInsensitive(directory, "GLOBAL.BSA") != null;

    private static bool TryValidateExplicitDirectory(string requested, out string gameDirectory, out string error)
    {
        var full = Path.GetFullPath(requested);

        if (IsValidArenaDirectory(full))
        {
            gameDirectory = full;
            error = string.Empty;
            return true;
        }

        var nested = Path.Combine(full, "ARENA");

        if (IsValidArenaDirectory(nested))
        {
            gameDirectory = nested;
            error = string.Empty;
            return true;
        }

        gameDirectory = string.Empty;
        error = $"Directory '{requested}' does not contain ACD.EXE and GLOBAL.BSA.";
        return false;
    }

    private List<string> EnumerateSearchDirectories()
    {
        var dirs = new List<string>();
        AddEnvironmentDirectory(dirs);
        AddIfExists(userPaths.GameDataDirectory, dirs);
        AddIfExists(Path.Combine(userPaths.GameDataDirectory, "ARENA"), dirs);
        AddIfExists(userPaths.RootDirectory, dirs);
        AddSteamDirectories(dirs);
        return dirs;
    }

    private static void AddEnvironmentDirectory(List<string> dirs)
    {
        var envDir = Environment.GetEnvironmentVariable("ARENADATA");

        if (string.IsNullOrWhiteSpace(envDir))
            return;

        var trimmed = envDir.Trim().Trim('"');

        if (trimmed.Length == 0)
            return;

        AddIfExists(trimmed, dirs);
        AddIfExists(Path.Combine(trimmed, "ARENA"), dirs);
    }

    private static void AddSteamDirectories(List<string> dirs)
    {
        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var steamRoot in CollectSteamRoots())
            AddSteamLibraryPaths(steamRoot, libraries);

        foreach (var library in libraries)
        {
            var common = Path.Combine(library, "steamapps", "common");
            AddIfExists(Path.Combine(common, "The Elder Scrolls Arena", "ARENA"), dirs);
            AddIfExists(Path.Combine(common, "The Elder Scrolls Arena"), dirs);
        }
    }

    private static List<string> CollectSteamRoots()
    {
        var roots = new List<string>();

        if (OperatingSystem.IsWindows())
        {
            var reg = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;

            if (!string.IsNullOrWhiteSpace(reg) && Directory.Exists(reg))
                roots.Add(reg);

            var programFiles = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");

            if (Directory.Exists(programFiles))
                roots.Add(programFiles);

            return roots;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsMacOS())
        {
            AddIfExists(Path.Combine(home, "Library", "Application Support", "Steam"), roots);
            return roots;
        }

        AddIfExists(Path.Combine(home, ".local", "share", "Steam"), roots);
        AddIfExists(Path.Combine(home, ".steam", "steam"), roots);
        AddIfExists(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"), roots);
        return roots;
    }

    private static void AddSteamLibraryPaths(string steamRoot, HashSet<string> libraries)
    {
        libraries.Add(Path.GetFullPath(steamRoot));
        var vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");

        if (!File.Exists(vdf))
            return;

        foreach (var line in File.ReadLines(vdf))
        {
            var field = line.Trim();

            if (!field.StartsWith("\"path\"", StringComparison.Ordinal))
                continue;

            var value = field[6..].Trim();

            if (value.Length < 2 || value[0] != '"' || value[^1] != '"')
                continue;

            var library = value[1..^1].Replace(@"\\", @"\");

            if (Directory.Exists(library))
                libraries.Add(Path.GetFullPath(library));
        }
    }

    private static void AddIfExists(string path, List<string> dirs)
    {
        if (Directory.Exists(path))
            dirs.Add(path);
    }
}
