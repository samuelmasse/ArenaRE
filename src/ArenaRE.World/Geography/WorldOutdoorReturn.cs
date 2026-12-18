namespace ArenaRE;

/// <summary>Saved outdoor return anchor, city gate exit nudge, and wilderness chunk origin.</summary>
public class WorldOutdoorReturn
{
    private Vec3i position;
    private int heading;
    private ArenaAreaKind areaKind;
    private string? mifName;
    private Vec2i gateTile;
    private bool hasGateNudge;
    private Vec2i wildBlockOrigin = new(WorldGeography.DefaultWildOrigin, WorldGeography.DefaultWildOrigin);

    /// <summary>Gets or sets the saved outdoor facing angle (0..511) for returning from interiors or dungeons.</summary>
    public int Heading
    {
        get => heading;
        set => heading = value & 0x1FF;
    }

    /// <summary>Gets or sets the saved outdoor .MIF name to restore when exiting an interior or dungeon.</summary>
    public string MifName
    {
        get => mifName ?? string.Empty;
        set => mifName = value;
    }

    /// <summary>Gets a reference to the saved outdoor world position.</summary>
    public ref Vec3i Position => ref position;
    /// <summary>Gets a reference to the saved outdoor area kind.</summary>
    public ref ArenaAreaKind AreaKind => ref areaKind;
    /// <summary>Gets a reference to the activated city gate tile coordinate for wilderness spawn nudging.</summary>
    public ref Vec2i GateTile => ref gateTile;
    /// <summary>Gets a reference to whether entering wilderness applies the city-gate spawn nudge.</summary>
    public ref bool HasGateNudge => ref hasGateNudge;
    /// <summary>Gets a reference to the current 2x2 wilderness chunk origin coordinates.</summary>
    public ref Vec2i WildBlockOrigin => ref wildBlockOrigin;

    /// <summary>Resets outdoor return anchor and wilderness chunk origin for a fresh start.</summary>
    public void Reset()
    {
        position = default;
        heading = 0;
        areaKind = ArenaAreaKind.City;
        mifName = string.Empty;
        wildBlockOrigin = new(WorldGeography.DefaultWildOrigin, WorldGeography.DefaultWildOrigin);
    }
}
