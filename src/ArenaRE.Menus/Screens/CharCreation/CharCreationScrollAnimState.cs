namespace ArenaRE;

/// <summary>Tamriel parchment unroll and optional generic scroll preamble animation state.</summary>
public struct CharCreationScrollAnimState
{
    /// <summary>Current vertical step (0..213) of the <c>TOP.DFA</c> parchment unroll.</summary>
    public int UnrollStep;
    /// <summary>Accumulated step timer for the <c>TOP.DFA</c> parchment unroll.</summary>
    public double UnrollTimer;
    /// <summary>Whether an optional <c>SCROLL.DFA</c> unroll preamble is currently active.</summary>
    public bool IsPlayingGenericScroll;
    /// <summary>Current frame index of the optional <c>SCROLL.DFA</c> preamble.</summary>
    public int GenericScrollFrame;
    /// <summary>Accumulated PIT-tick timer for the optional <c>SCROLL.DFA</c> preamble.</summary>
    public double GenericScrollTimer;
}
