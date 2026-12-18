namespace ArenaRE;

/// <summary>41-byte Tavern errand record (4 active slots).</summary>
public struct TavernErrandRecord
{
    /// <summary>Exact binary record byte size (41 bytes).</summary>
    public const int DosBytes = 0x29;

    /// <summary>Initial flags written when creating an offered errand (Offered | Errand).</summary>
    public const ushort InitialFlags = 0b0000_0001_1000_0000;

    /// <summary>Shared seed, flags, sub-value, and deadline header.</summary>
    public QuestRecordHeader Header;

    /// <summary>Shared giver, goal, reward, and location endpoints.</summary>
    public QuestRecordEndpoints Endpoints;

    /// <summary>Packed escort pay (low byte) and relation/escort count (high byte).</summary>
    public ushort Word26;

    /// <summary>Person sex / escort flag byte (0 = male, 1 = female).</summary>
    public byte PersonSex;

    /// <summary>Gets or sets the escort pay byte in the low byte of <see cref="Word26"/>.</summary>
    public byte EscortPay
    {
        readonly get => (byte)(Word26 & 0xFF);
        set => Word26 = (ushort)((Word26 & 0xFF00) | value);
    }

    /// <summary>Gets or sets the escort count / relation index byte in the high byte of <see cref="Word26"/>.</summary>
    public byte RelationIndex
    {
        readonly get => (byte)(Word26 >> 8);
        set => Word26 = (ushort)((Word26 & 0x00FF) | (value << 8));
    }
}
