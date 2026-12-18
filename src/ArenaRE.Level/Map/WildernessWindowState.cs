namespace ArenaRE;

/// <summary>Mutable 64x64 wilderness block map and 2x2 sliding window tracking state.</summary>
[Level]
public class WildernessWindowState
{
    private readonly byte[] wildGrid = new byte[WildernessBlockRules.WildGridCells];
    private readonly byte[] loadedWindowBlocks = [0xFF, 0xFF, 0xFF, 0xFF];
    private Vec2i origin = new(WorldGeography.DefaultWildOrigin, WorldGeography.DefaultWildOrigin);
    private Vec2i lastWildPos;
    private bool hasLastWildPos;
    private bool isFrozen;

    /// <summary>Gets the 64x64 deterministic wilderness block grid (row-major <c>(y &lt;&lt; 6) | x</c>).</summary>
    public byte[] WildGrid => wildGrid;

    /// <summary>Gets the 4 currently loaded 2x2 wilderness quadrant block IDs (TL, TR, BL, BR).</summary>
    public byte[] LoadedWindowBlocks => loadedWindowBlocks;

    /// <summary>Gets or sets the current 2x2 wilderness sliding window origin.</summary>
    public Vec2i Origin
    {
        get => origin;
        set => origin = value;
    }

    /// <summary>Gets or sets the previous player position used to detect quarter crossings.</summary>
    public Vec2i LastWildPos
    {
        get => lastWildPos;
        set => lastWildPos = value;
    }

    /// <summary>Gets or sets whether <see cref="LastWildPos"/> has been initialized for the active wilderness.</summary>
    public bool HasLastWildPos
    {
        get => hasLastWildPos;
        set => hasLastWildPos = value;
    }

    /// <summary>Gets or sets whether wilderness window streaming is temporarily frozen.</summary>
    public bool IsFrozen
    {
        get => isFrozen;
        set => isFrozen = value;
    }
}
