namespace ArenaRE;

/// <summary>Initializes user directories and loads verified Arena CD-ROM v1.07 files when present.</summary>
[AppLoader]
public class AppLoader(
    Log log,
    GameUserPaths userPaths,
    AppInstallation installation,
    AppArenaContent content)
{
    /// <summary>Creates <c>Documents/My Games/ArenaRE/</c> and mounts the resolved Arena installation.</summary>
    public void Run()
    {
        userPaths.EnsureCreated();
        Directory.CreateDirectory(userPaths.GameDataDirectory);
        Directory.CreateDirectory(userPaths.SavesDirectory);

        if (!installation.TryResolveGameDirectory(out var gameDir, out var resolveError))
        {
            content.SetMissing(resolveError);
            log.Warn(resolveError);
            return;
        }

        if (!content.TryLoad(gameDir, out var loadError))
        {
            log.Warn(loadError);
            return;
        }

        log.Info($"Loaded The Elder Scrolls: Arena CD v1.07 from '{gameDir}' " +
            $"({content.Archive.BsaEntryCount} BSA entries, {content.Archive.LooseFileCount} loose overrides).");
    }
}
