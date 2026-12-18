namespace ArenaRE;

/// <summary>Persisted engine-level metadata (CITYDATA override, INF name, map size/flags, locks, and triggers).</summary>
public class WorldSavedEngineMeta
{
    private readonly List<MifLock> savedLocks = [];
    private readonly List<MifTrigger> savedTriggers = [];
    private CityDataTable? savedCityData;
    private string? savedInfName;
    private Vec2i savedMapSize;
    private ushort savedMapFlags;
    private ushort savedLevelFlags;

    /// <summary>Gets door lock records restored from engine level state (up to 64).</summary>
    public List<MifLock> SavedLocks => savedLocks;
    /// <summary>Gets floor trigger records restored from engine level state (up to 64).</summary>
    public List<MifTrigger> SavedTriggers => savedTriggers;

    /// <summary>Gets or sets the saved .INF descriptor filename.</summary>
    public string SavedInfName
    {
        get => savedInfName ?? string.Empty;
        set => savedInfName = value;
    }

    /// <summary>Gets a reference to the save-persisted CITYDATA override holding discovered dungeon flags.</summary>
    public ref CityDataTable? SavedCityData => ref savedCityData;
    /// <summary>Gets a reference to the saved voxel map dimensions.</summary>
    public ref Vec2i SavedMapSize => ref savedMapSize;
    /// <summary>Gets a reference to the saved engine map flags word.</summary>
    public ref ushort SavedMapFlags => ref savedMapFlags;
    /// <summary>Gets a reference to the saved engine level flags word.</summary>
    public ref ushort SavedLevelFlags => ref savedLevelFlags;
}
