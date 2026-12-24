namespace ArenaRE;

/// <summary>Loaded level geometry metadata, .INF descriptor, elevation limits, and active area flags.</summary>
public class VoxelGridMetadata
{
    private const byte FlagHasCeiling = 0b0000_0001;
    private const byte FlagHasFog = 0b0000_0010;
    private const byte FlagNoDescend = 0b0000_0100;
    private const byte FlagOutdoorSky = 0b0000_1000;
    private const byte FlagEffectFlatsQuarterDepth = 0b0001_0000;
    private const byte FlagLoadedFromSave = 0b0010_0000;
    private const byte FlagProceduralDungeon = 0b0100_0000;

    private InfDescriptor? inf;
    private ArenaAreaKind areaKind;
    private Vec2i mapSize;
    private int ceilingHeight;
    private ushort dosOccupant = 0xFFFF;
    private int maxStepHeight = VoxelCollisionRules.DefaultMaxStepHeight;
    private Vec2i lastDoorTriggerTile;
    private byte flags;

    /// <summary>Gets the loaded .INF level descriptor.</summary>
    public InfDescriptor? Inf => inf;
    /// <summary>Gets the active area kind.</summary>
    public ArenaAreaKind AreaKind => areaKind;
    /// <summary>Gets the active map tile dimensions.</summary>
    public Vec2i MapSize => mapSize;
    /// <summary>Gets the level ceiling height in world units (default 100).</summary>
    public int CeilingHeight => ceilingHeight;
    /// <summary>Gets whether this level renders an enclosed indoor ceiling.</summary>
    public bool HasCeiling => (flags & FlagHasCeiling) != 0;
    /// <summary>Gets whether fog shading (FOG.LGT) is active.</summary>
    public bool HasFog => (flags & FlagHasFog) != 0;
    /// <summary>Gets the last door tile coordinate encountered while building a 16x16 collision mask.</summary>
    public Vec2i LastDoorTriggerTile => lastDoorTriggerTile;

    /// <summary>Gets or sets whether descending stairs are barred on this level.</summary>
    public bool IsNoDescend
    {
        get => (flags & FlagNoDescend) != 0;
        set => flags = value ? (byte)(flags | FlagNoDescend) : (byte)(flags & ~FlagNoDescend);
    }

    /// <summary>Gets or sets whether this level uses outdoor sky and outdoor water depth rules.</summary>
    public bool IsOutdoorSky
    {
        get => (flags & FlagOutdoorSky) != 0;
        set => flags = value ? (byte)(flags | FlagOutdoorSky) : (byte)(flags & ~FlagOutdoorSky);
    }

    /// <summary>Gets or sets whether spell explosion effect flats 0..11 carry quarter-depth.</summary>
    public bool EffectFlatsQuarterDepth
    {
        get => (flags & FlagEffectFlatsQuarterDepth) != 0;
        set => flags = value
            ? (byte)(flags | FlagEffectFlatsQuarterDepth)
            : (byte)(flags & ~FlagEffectFlatsQuarterDepth);
    }

    /// <summary>Gets or sets whether this level instance was restored directly from a saved game slot.</summary>
    public bool IsLoadedFromSave
    {
        get => (flags & FlagLoadedFromSave) != 0;
        set => flags = value ? (byte)(flags | FlagLoadedFromSave) : (byte)(flags & ~FlagLoadedFromSave);
    }

    /// <summary>Gets or sets whether this level was generated as a procedural dungeon rather than a hand-crafted MIF.</summary>
    public bool IsProceduralDungeon
    {
        get => (flags & FlagProceduralDungeon) != 0;
        set => flags = value ? (byte)(flags | FlagProceduralDungeon) : (byte)(flags & ~FlagProceduralDungeon);
    }

    /// <summary>Gets or sets the maximum raised-block step-up height in world units (default 48).</summary>
    public int MaxStepHeight
    {
        get => maxStepHeight > 0 ? maxStepHeight : VoxelCollisionRules.DefaultMaxStepHeight;
        set => maxStepHeight = value;
    }

    /// <summary>Gets a writable reference to the last queried occupant index, player offset, or 0xFFFF sentinel.</summary>
    public ref ushort DosOccupant => ref dosOccupant;

    /// <summary>Resets all level geometry metadata for a newly loaded map.</summary>
    public void Reset(Vec2i size, ArenaAreaKind kind, InfDescriptor? descriptor)
    {
        var isWild = kind == ArenaAreaKind.Wilderness;
        var isCity = kind == ArenaAreaKind.City;
        var isIndoor = !isWild && !isCity;

        inf = descriptor;
        areaKind = kind;
        mapSize = new(
            Math.Clamp(size.X, 1, VoxelCollisionRules.GridDim),
            Math.Clamp(size.Y, 1, VoxelCollisionRules.GridDim));
        ceilingHeight = descriptor != null ? descriptor.Metadata.CeilingHeight : 100;
        maxStepHeight = VoxelCollisionRules.DefaultMaxStepHeight;
        lastDoorTriggerTile = default;
        flags = FlagEffectFlatsQuarterDepth;

        if (isIndoor)
            flags |= FlagHasCeiling;

        if (descriptor != null && descriptor.Metadata.HasFog)
            flags |= FlagHasFog;

        if (isWild || isCity)
            flags |= FlagOutdoorSky;
    }

    internal void SetLastDoorTriggerTile(Vec2i tile) => lastDoorTriggerTile = tile;

    internal void SetCeilingHeight(int value) => ceilingHeight = value;
}
