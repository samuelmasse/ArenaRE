namespace ArenaRE;

/// <summary>Per-tick attribute, hit point, spell point, and fatigue deltas for one phase of an active effect.</summary>
public class EffectPhaseDeltas
{
    private readonly sbyte[] attrDeltas = new sbyte[WorldPlayer.AttributeCount];
    private short hpDelta;
    private short spDelta;
    private short fatigueDelta;

    /// <summary>Gets the 8 signed per-tick attribute percentage deltas.</summary>
    public sbyte[] AttrDeltas => attrDeltas;

    /// <summary>Gets a reference to the per-tick hit point delta.</summary>
    public ref short HpDelta => ref hpDelta;
    /// <summary>Gets a reference to the per-tick spell point delta.</summary>
    public ref short SpDelta => ref spDelta;
    /// <summary>Gets a reference to the per-tick pre-shift fatigue delta.</summary>
    public ref short FatigueDelta => ref fatigueDelta;

    /// <summary>Zeroes all attribute and vital deltas.</summary>
    public void Clear()
    {
        attrDeltas.AsSpan().Clear();
        hpDelta = 0;
        spDelta = 0;
        fatigueDelta = 0;
    }
}
