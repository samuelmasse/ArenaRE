namespace ArenaRE;

/// <summary>52-byte Palace radiant quest record (4 active slots).</summary>
public struct PalaceQuestRecord
{
    /// <summary>Exact binary record byte size (52 bytes).</summary>
    public const int DosBytes = 0x34;

    /// <summary>Sentinel giver dword stored in all Palace quests.</summary>
    public const uint PalaceGiverDword = 0xAAAA_AAAAu;

    /// <summary>Sentinel giver ID compared against Palace talker.</summary>
    public const ushort PalaceGiverId = 0xAAAA;

    /// <summary>Shared seed, flags, sub-value, and deadline header.</summary>
    public QuestRecordHeader Header;

    /// <summary>Shared giver, goal, reward, and location endpoints.</summary>
    public QuestRecordEndpoints Endpoints;

    /// <summary>Extended Palace dungeon and target fields.</summary>
    public PalaceQuestDetail Detail;

    /// <summary>Packed daily pay-per-level (low byte) and relation/pay-rank (high byte).</summary>
    public ushort Word26;

    /// <summary>Quest person sex / escort flag byte (0 = male, 1 = female).</summary>
    public byte PersonSex;

    /// <summary>Gets or sets the daily pay-per-level byte stored in the low byte of <see cref="Word26"/>.</summary>
    public byte PayPerDay
    {
        readonly get => (byte)(Word26 & 0xFF);
        set => Word26 = (ushort)((Word26 & 0xFF00) | value);
    }

    /// <summary>Gets or sets the relation/pay-rank byte stored in the high byte of <see cref="Word26"/>.</summary>
    public byte RelationIndex
    {
        readonly get => (byte)(Word26 >> 8);
        set => Word26 = (ushort)((Word26 & 0x00FF) | (value << 8));
    }
}
