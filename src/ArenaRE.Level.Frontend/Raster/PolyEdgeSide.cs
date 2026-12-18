namespace ArenaRE;

/// <summary>Active 16.16 fixed-point edge walker state for one side of a convex polygon.</summary>
public struct PolyEdgeSide
{
    /// <summary>Current vertex index along the polygon perimeter.</summary>
    public int VertIdx;
    /// <summary>Target Y coordinate where the current edge terminates.</summary>
    public int EndY;
    /// <summary>Current 16.16 fixed-point screen X position.</summary>
    public uint XFixed;
    /// <summary>Current 16.16 fixed-point U texture coordinate.</summary>
    public uint UFixed;
    /// <summary>Current 16.16 fixed-point V texture coordinate.</summary>
    public uint VFixed;
    /// <summary>Per-scanline 16.16 fixed-point X delta.</summary>
    public uint StepX;
    /// <summary>Per-scanline 16.16 fixed-point U delta.</summary>
    public uint StepU;
    /// <summary>Per-scanline 16.16 fixed-point V delta.</summary>
    public uint StepV;
}
