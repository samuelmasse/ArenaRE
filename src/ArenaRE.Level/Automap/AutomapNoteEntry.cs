namespace ArenaRE;

/// <summary>Single 64-byte automap note record storing encoded map or screen coordinates and ASCII note text.</summary>
public readonly record struct AutomapNoteEntry(ushort RawX, ushort Y, string Text)
{
    /// <summary>Gets whether this note slot is occupied.</summary>
    public bool IsOccupied => RawX != 0;

    /// <summary>Gets whether this note uses screen-relative coordinates rather than map tile coordinates.</summary>
    public bool IsScreenCoord => (RawX & AutomapRules.NoteScreenCoordBit) != 0;

    /// <summary>Gets the 15-bit unmasked X coordinate.</summary>
    public ushort MaskedX => (ushort)(RawX & AutomapRules.NoteCoordMask);
}
