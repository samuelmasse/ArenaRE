namespace ArenaRE;

/// <summary>Viewport storage classification, world-unit center, tile origin, and hold-pan timer for the Automap.</summary>
public struct AutomapViewportState
{
    /// <summary>Persistence classification for the active area.</summary>
    public AutomapStorageKind StorageKind;

    /// <summary>32-bit archive lookup key for the active area.</summary>
    public uint AutomapKey;

    /// <summary>Whether the active area uses wilderness 1-pass rendering.</summary>
    public bool IsWilderness;

    /// <summary>Viewport center X in world units.</summary>
    public ushort CenterX;

    /// <summary>Viewport center Y in world units.</summary>
    public ushort CenterY;

    /// <summary>Viewport left-boundary tile column.</summary>
    public short MapLeft;

    /// <summary>Viewport top-boundary tile row.</summary>
    public short MapTop;

    /// <summary>Accumulated hold-to-pan repeat timer in seconds.</summary>
    public double PanHoldTimer;
}
