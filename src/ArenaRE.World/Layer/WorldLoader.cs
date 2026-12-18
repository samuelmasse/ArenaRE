namespace ArenaRE;

/// <summary>Initializes playthrough-scoped world data (CITYDATA, TEMPLATE.DAT, SPELLS.LST, RNG).</summary>
[WorldLoader]
public class WorldLoader(Log log, WorldSession session)
{
    /// <summary>Loads static world tables and seeds RNG from environment ticks.</summary>
    public void Run()
    {
        session.Rng.SeedFromTicks((uint)Environment.TickCount64);
        session.LoadStaticData();
        log.Info($"WorldScope loaded ({session.State.Archive.StandardSpells.Count} standard spells).");
    }
}
