namespace ArenaRE;

/// <summary>Relocation entry extracted from an unpacked DOS executable.</summary>
public readonly record struct AcdRelocation(ushort Segment, ushort Offset)
{
    /// <summary>Gets the 20-bit linear byte offset within the unpacked image.</summary>
    public int Linear => (Segment << 4) + Offset;
}
