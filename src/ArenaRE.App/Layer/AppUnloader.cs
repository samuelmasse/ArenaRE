namespace ArenaRE;

/// <summary>Releases pure application services on shutdown.</summary>
[AppLoader]
public class AppUnloader(Log log)
{
    /// <summary>Logs pure application scope teardown.</summary>
    public void Run() => log.Info("ArenaRE app scope unloaded.");
}
