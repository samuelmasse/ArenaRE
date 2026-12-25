namespace ArenaRE;

/// <summary>Shared giver, goal, reward, and location endpoints for Palace quests and Tavern errands.</summary>
public struct QuestRecordEndpoints
{
    /// <summary>32-bit giver descriptor.</summary>
    public uint Giver;

    /// <summary>32-bit goal descriptor (tile/dungeon index in low word, name words in high word).</summary>
    public uint Goal;

    /// <summary>Primary gold reward.</summary>
    public uint RewardGold;

    /// <summary>Bonus gold word (low byte also stores active face or item slot ID).</summary>
    public ushort BonusGold;

    /// <summary>Ambush table row or organization place kind index.</summary>
    public ushort PlaceKind;

    /// <summary>Target city location ID byte.</summary>
    public byte TargetLocationId;

    /// <summary>Giver city location ID byte.</summary>
    public byte GiverLocationId;

    /// <summary>Gets or sets the active face/item ID byte stored in the low byte of <see cref="BonusGold"/>.</summary>
    public byte ItemId
    {
        readonly get => (byte)(BonusGold & 0xFF);
        set => BonusGold = (ushort)((BonusGold & 0xFF00) | value);
    }

    /// <summary>Gets the giver X coordinate byte from the low word of <see cref="Giver"/>.</summary>
    public readonly byte GiverX => (byte)(Giver & 0xFFu);

    /// <summary>Gets the giver Y coordinate byte from the low word of <see cref="Giver"/>.</summary>
    public readonly byte GiverY => (byte)((Giver >> 8) & 0xFFu);

    /// <summary>Gets the packed alternate place words from the high word of <see cref="Giver"/>.</summary>
    public readonly ushort PlaceWordsAlt => (ushort)(Giver >> 16);

    /// <summary>Gets the goal X coordinate byte.</summary>
    public readonly byte GoalX => (byte)(Goal & 0xFFu);

    /// <summary>Gets the goal Y coordinate byte.</summary>
    public readonly byte GoalY => (byte)((Goal >> 8) & 0xFFu);

    /// <summary>Gets the packed goal prefix/suffix word pair.</summary>
    public readonly ushort GoalWords => (ushort)(Goal >> 16);
}
