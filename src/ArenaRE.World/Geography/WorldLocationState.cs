namespace ArenaRE;

/// <summary>Active Tamriel region, settlement, MIF filename, and procedural seed state.</summary>
public class WorldLocationState
{
    private ArenaAreaKind areaKind;
    private int provinceIndex;
    private int regionQuadrant;
    private int locationId;
    private int locationKind;
    private string? locationName;
    private string? activeMifName;
    private uint locationSeed;

    /// <summary>Gets the active 0..35 regional weather slot index for the current province and quadrant.</summary>
    public int ActiveRegionSlot => Math.Clamp(provinceIndex * 4 + (regionQuadrant & 3), 0, WorldGeography.WeatherProvinceSlots - 1);

    /// <summary>Gets or sets the active 0..8 province index (8 = Imperial Province).</summary>
    public int ProvinceIndex
    {
        get => provinceIndex;
        set => provinceIndex = Math.Clamp(value, 0, 8);
    }

    /// <summary>Gets or sets the active 0..3 sub-region quadrant within <see cref="ProvinceIndex"/>.</summary>
    public int RegionQuadrant
    {
        get => regionQuadrant;
        set => regionQuadrant = value & 3;
    }

    /// <summary>Gets or sets the human-readable current place name.</summary>
    public string LocationName
    {
        get => locationName ?? WorldGeography.StartDungeonName;
        set => locationName = value;
    }

    /// <summary>Gets or sets the active .MIF level filename.</summary>
    public string ActiveMifName
    {
        get => activeMifName ?? WorldGeography.StartDungeonMif;
        set => activeMifName = value;
    }

    /// <summary>Gets a reference to the active area kind.</summary>
    public ref ArenaAreaKind AreaKind => ref areaKind;
    /// <summary>Gets a reference to the active location ID within the province.</summary>
    public ref int LocationId => ref locationId;
    /// <summary>Gets a reference to the active location kind (0=City, 1=Town, 2=Village, 3=Dungeon).</summary>
    public ref int LocationKind => ref locationKind;
    /// <summary>Gets a reference to the procedural dungeon or city seed for the active location.</summary>
    public ref uint LocationSeed => ref locationSeed;

    /// <summary>Resets location state to the opening Imperial Dungeons.</summary>
    public void EnterStartDungeon()
    {
        areaKind = ArenaAreaKind.StartDungeon;
        provinceIndex = 8;
        regionQuadrant = 0;
        locationId = 0x23;
        locationKind = WorldGeography.LocationKindDungeon;
        locationName = WorldGeography.StartDungeonName;
        activeMifName = WorldGeography.StartDungeonMif;
        locationSeed = 0x0023u;
    }
}
