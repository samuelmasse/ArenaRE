namespace ArenaRE;

/// <summary>19-byte Artifact Quest chain state block.</summary>
public struct ArtifactQuestState
{
    /// <summary>Exact binary byte size of the artifact quest state block (19 bytes).</summary>
    public const int DosBytes = 0x13;

    /// <summary>Flag bit 0: informant has already fixed a gold price.</summary>
    public const byte FlagPriceNamed = 0b0000_0001;

    /// <summary>Flag bit 1: artifact rumor/informant quest is active.</summary>
    public const byte FlagActive = 0b0000_0010;

    /// <summary>Flag bit 2: informant has revealed the Map Dungeon.</summary>
    public const byte FlagTold = 0b0000_0100;

    /// <summary>Flag bit 3: player has already spoken to the informant at least once.</summary>
    public const byte FlagMet = 0b0000_1000;

    /// <summary>Unset province or dungeon local index sentinel (0xFF).</summary>
    public const byte UnsetByte = 0xFF;

    /// <summary>Active artifact step index (0..15, or 0x8E during Oghma finale).</summary>
    public byte Step;

    /// <summary>32-bit tavern record dword (low 16 bits = informant talker ID; high 16 bits = tavern name words).</summary>
    public uint TavernSeed;

    /// <summary>Map Dungeon reference (local index and province).</summary>
    public QuestDungeonRef Primary;

    /// <summary>Artifact Dungeon reference (local index and province).</summary>
    public QuestDungeonRef Second;

    /// <summary>Artifact quest flag bits.</summary>
    public byte Flags;

    /// <summary>16-bit bitmask of already-drawn artifact steps.</summary>
    public ushort DoneMask;

    /// <summary>Rumor start timestamp and informant availability window.</summary>
    public ArtifactTimingState Timing;

    /// <summary>Negotiated gold price before entering dungeon, or target chest map square inside the dungeon.</summary>
    public ushort TargetOrPrice;

    /// <summary>Gets whether the artifact rumor/informant quest is active.</summary>
    public readonly bool IsActive => (Flags & FlagActive) != 0;

    /// <summary>Gets whether the informant has revealed the Map Dungeon.</summary>
    public readonly bool IsTold => (Flags & FlagTold) != 0;

    /// <summary>Gets whether the player has already met the informant.</summary>
    public readonly bool IsMet => (Flags & FlagMet) != 0;

    /// <summary>Gets whether the informant price is fixed.</summary>
    public readonly bool IsPriceNamed => (Flags & FlagPriceNamed) != 0;

    /// <summary>Gets the 16-bit informant talker ID stored in the low word of <see cref="TavernSeed"/>.</summary>
    public readonly ushort InformantTalkerId => (ushort)(TavernSeed & 0xFFFFu);

    /// <summary>Gets the packed tavern prefix/suffix word pair stored in the high word of <see cref="TavernSeed"/>.</summary>
    public readonly ushort TavernWords => (ushort)(TavernSeed >> 16);
}
