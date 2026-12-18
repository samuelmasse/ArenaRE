namespace ArenaRE;

/// <summary>Persisted automap slot holding 128x128 visibility bytes and tile notes (up to 16 slots).</summary>
public class AutomapSlotRecord(uint locationKey)
{
    /// <summary>Total byte count of an unpacked 128x128 automap visibility plane.</summary>
    public const int AutomapBufferBytes = 16384;
    /// <summary>Total byte count of a 2-bit packed automap visibility plane.</summary>
    public const int AutomapPackedBytes = 4096;
    /// <summary>Maximum persisted automap slots in the round-robin archive.</summary>
    public const int MaxArchiveSlots = 16;

    private readonly byte[] seen = new byte[AutomapBufferBytes];
    private readonly Dictionary<Vec2i, string> notes = [];
    private uint locationKey = locationKey;

    /// <summary>Gets the 16,384-byte unpacked visibility grid (128x128 tiles).</summary>
    public byte[] Seen => seen;
    /// <summary>Gets user-authored automap notes keyed by map tile coordinate.</summary>
    public Dictionary<Vec2i, string> Notes => notes;

    /// <summary>Gets a reference to the 32-bit automap archive key.</summary>
    public ref uint LocationKey => ref locationKey;

    /// <summary>Creates an empty automap slot record with location key 0.</summary>
    public AutomapSlotRecord() : this(0u) { }
}
