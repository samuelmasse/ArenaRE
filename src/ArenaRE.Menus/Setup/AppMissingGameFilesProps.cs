namespace ArenaRE;

/// <summary>View model properties for <see cref="AppMissingGameFilesMenu"/>.</summary>
public readonly record struct AppMissingGameFilesProps(
    string GameDataDirectory,
    string? RequestedDirectory,
    Func<string> GetStatus,
    Action OpenGameDataFolder,
    Action OpenSteam,
    Action Rescan,
    Action Quit);
