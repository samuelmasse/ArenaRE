namespace ArenaRE;

/// <summary>Dual-edge scanline stepping state for 2D convex polygon rasterization.</summary>
public struct PolyEdgeState
{
    /// <summary>Current integer screen scanline Y.</summary>
    public int CurY;
    /// <summary>Remaining perimeter vertices before rasterization completes.</summary>
    public int VertsRemaining;
    /// <summary>Forward-walked edge tracking span end coordinates.</summary>
    public PolyEdgeSide Left;
    /// <summary>Backward-walked edge tracking span start coordinates.</summary>
    public PolyEdgeSide Right;
}
