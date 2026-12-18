namespace ArenaRE;

/// <summary>Change-detection snapshot tracking when area, climate, weather, or sky day transitions occur.</summary>
public struct LevelSkyAreaSyncState
{
    /// <summary>Whether catalog sky motion and projection parameters have been applied.</summary>
    public bool ExeTablesLoaded;
    /// <summary>Last synchronized area kind.</summary>
    public ArenaAreaKind LastAreaKind;
    /// <summary>Last synchronized province index.</summary>
    public int LastProvinceIndex;
    /// <summary>Last synchronized location identifier.</summary>
    public int LastLocationId;
    /// <summary>Last synchronized location seed.</summary>
    public uint LastLocationSeed;
    /// <summary>Last synchronized climate code.</summary>
    public byte LastClimateCode;
    /// <summary>Last synchronized active weather code.</summary>
    public byte LastSkyWeatherCode;
    /// <summary>Last synchronized 5-bit sky day.</summary>
    public int LastSkyDay;
}
