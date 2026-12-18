namespace ArenaRE;

/// <summary>Single 64-byte map note entry inside an AUTOMAP.0x record.</summary>
public readonly record struct DosAutomapNote(ushort RawX, ushort Y, string Text)
{
    /// <summary>Gets whether this note slot is occupied (<see cref="RawX"/> != 0).</summary>
    public bool IsOccupied => RawX != 0;
    /// <summary>Gets whether bit 0x8000 is set on <see cref="RawX"/>.</summary>
    public bool IsScreenCoord => (RawX & DosSaveCodec.AutomapNoteScreenBit) != 0;
    /// <summary>Gets the 15-bit masked X coordinate (<see cref="RawX"/> &amp; 0x7FFF).</summary>
    public int CoordX => RawX & 0x7FFF;
}
