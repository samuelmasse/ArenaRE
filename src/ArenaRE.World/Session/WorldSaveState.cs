namespace ArenaRE;

/// <summary>Grouped save staging buffers and saved engine-level metadata for a world session.</summary>
public class WorldSaveState
{
    private readonly WorldSaveBuffers buffers = new();
    private readonly WorldSavedEngineMeta meta = new();
    private readonly WorldSavedLevelExtras extras = new();

    /// <summary>Gets screenshot, palette, pending snapshot, and raw engine block buffers.</summary>
    public WorldSaveBuffers Buffers => buffers;
    /// <summary>Gets saved CITYDATA override, INF filename, map dimensions/flags, locks, and triggers.</summary>
    public WorldSavedEngineMeta Meta => meta;
    /// <summary>Gets extended saved level lights, targets, MIF header, level file, and actor slots.</summary>
    public WorldSavedLevelExtras Extras => extras;
}
