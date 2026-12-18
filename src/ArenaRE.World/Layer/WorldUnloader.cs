namespace ArenaRE;

/// <summary>Logs and tears down playthrough-scoped world state.</summary>
[WorldLoader]
public class WorldUnloader(Log log)
{
    /// <summary>Runs clean world teardown.</summary>
    public void Run() => log.Info("ArenaRE world scope unloaded.");
}
