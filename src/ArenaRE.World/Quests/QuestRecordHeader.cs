namespace ArenaRE;

/// <summary>Shared seed, flags, sub-value, and schedule header for Palace quests and Tavern errands.</summary>
public struct QuestRecordHeader
{
    /// <summary>Flag bit 0: Stage 3 escort deadline warning has been displayed.</summary>
    public const ushort FlagWarned = 0b0000_0000_0000_0001;

    /// <summary>Flag bit 5: objective reached, item delivered, or creature killed.</summary>
    public const ushort FlagGoalReached = 0b0000_0000_0010_0000;

    /// <summary>Flag bits 6..7: <see cref="QuestKind"/> mask.</summary>
    public const ushort KindMask = 0b0000_0000_1100_0000;

    /// <summary>Flag bit 8: distinguishes Tavern errands from Palace quests.</summary>
    public const ushort FlagErrand = 0b0000_0001_0000_0000;

    /// <summary>Flag bits 9..11: <see cref="QuestStage"/> mask.</summary>
    public const ushort StageMask = 0b0000_1110_0000_0000;

    /// <summary>Flag bits 12..15: <see cref="QuestGoalKind"/> mask.</summary>
    public const ushort GoalMask = 0b1111_0000_0000_0000;

    /// <summary>32-bit quest seed used for monster names and dungeon placement.</summary>
    public uint Word0;

    /// <summary>16-bit flags word encoding goal kind, stage, errand bit, slot kind, and progress.</summary>
    public ushort Flags;

    /// <summary>Sub-value word (amount, escort rank, or item index).</summary>
    public ushort SubValue;

    /// <summary>Quest start timestamp in total Tamriel minutes.</summary>
    public uint StartMinutes;

    /// <summary>Quest deadline timestamp in total Tamriel minutes.</summary>
    public uint DeadlineMinutes;

    /// <summary>32-bit quest name seed.</summary>
    public uint QuestSeed;

    /// <summary>Gets or sets the slot lifecycle kind in bits 6..7 of <see cref="Flags"/>.</summary>
    public QuestKind Kind
    {
        readonly get => (QuestKind)((Flags & KindMask) >> 6);
        set => Flags = (ushort)((Flags & ~KindMask) | (((ushort)value & 0x03) << 6));
    }

    /// <summary>Gets or sets the quest stage in bits 9..11 of <see cref="Flags"/>.</summary>
    public QuestStage Stage
    {
        readonly get => (QuestStage)((Flags & StageMask) >> 9);
        set => Flags = (ushort)((Flags & ~StageMask) | (((ushort)value & 0x07) << 9));
    }

    /// <summary>Gets or sets the quest goal kind in bits 12..15 of <see cref="Flags"/>.</summary>
    public QuestGoalKind GoalKind
    {
        readonly get => (QuestGoalKind)((Flags & GoalMask) >> 12);
        set => Flags = (ushort)((Flags & ~GoalMask) | (((ushort)value & 0x0F) << 12));
    }

    /// <summary>Gets or sets whether objective completion bit 5 is set.</summary>
    public bool GoalReached
    {
        readonly get => (Flags & FlagGoalReached) != 0;
        set => Flags = value ? (ushort)(Flags | FlagGoalReached) : (ushort)(Flags & ~FlagGoalReached);
    }

    /// <summary>Gets or sets whether Stage 3 deadline warning bit 0 is set.</summary>
    public bool Warned
    {
        readonly get => (Flags & FlagWarned) != 0;
        set => Flags = value ? (ushort)(Flags | FlagWarned) : (ushort)(Flags & ~FlagWarned);
    }
}
