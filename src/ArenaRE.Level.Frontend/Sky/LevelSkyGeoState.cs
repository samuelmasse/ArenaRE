namespace ArenaRE;

/// <summary>Geographic latitude, local province coordinates, and area starfield seed.</summary>
public struct LevelSkyGeoState
{
    /// <summary>Active folded latitude angle derived from world map Y.</summary>
    public ushort PlaceLatitude;
    /// <summary>Active celestial latitude offset.</summary>
    public ushort MoonLatitudeOffset;
    /// <summary>Province-local X coordinate of the active settlement.</summary>
    public ushort LocationLocalX;
    /// <summary>Province-local Y coordinate of the active settlement.</summary>
    public ushort LocationLocalY;
    /// <summary>Deterministic 32-bit starfield RNG seed.</summary>
    public uint AreaStarSeed;
}
