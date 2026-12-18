namespace ArenaRE;

/// <summary>Mutable building identity and seed context for an open shop session.</summary>
public struct ShopBuildingIdentityState
{
    /// <summary>Configured shop or building service kind.</summary>
    public ArenaShopKind ShopKind;

    /// <summary>Corresponding <see cref="WorldGeography"/> building kind code.</summary>
    public int BuildingKind;

    /// <summary>Active city building record index, or -1 if synthetic.</summary>
    public int BuildingIndex;

    /// <summary>Clamped city type tier (<c>0..2</c>).</summary>
    public byte CityType;

    /// <summary>Packed province/location/building key used for repair jobs and room rentals.</summary>
    public uint LocationKey;

    /// <summary>Deterministic building stock seed.</summary>
    public uint ShopSeed;

    /// <summary>Deterministic shopkeeper/drink seed.</summary>
    public uint ShopkeeperSeed;
}
