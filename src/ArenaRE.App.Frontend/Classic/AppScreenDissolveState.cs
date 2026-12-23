namespace ArenaRE;

/// <summary>Active screen dissolve animation timing and LCG state for <see cref="AppScreenDissolve"/>.</summary>
public struct AppScreenDissolveState
{
    /// <summary>Persistent 16-bit LCG dissolve RNG state across screens.</summary>
    public ushort LcgState;

    /// <summary>Remaining pixel scatter iterations in the active dissolve.</summary>
    public int Remaining;

    /// <summary>Accumulated sub-retrace timer in seconds.</summary>
    public double RetraceTimer;

    /// <summary>Sub-frame time carried past the final dissolve retrace.</summary>
    public double OverflowSeconds;

    /// <summary>Whether a dissolve animation is currently running.</summary>
    public bool IsActive;

    /// <summary>Whether the source framebuffer's 320x147 classic 3D viewport was blanked to index 0 at dissolve start.</summary>
    public bool IsSourceViewportBlanked;
}
