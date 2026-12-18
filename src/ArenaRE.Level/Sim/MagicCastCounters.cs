namespace ArenaRE;

/// <summary>Scalar spell-casting counters and active slot indices for <see cref="LevelMagicState"/>.</summary>
public struct MagicCastCounters
{
    /// <summary>Default initial cast counters matching the default starter spell selection.</summary>
    public static MagicCastCounters Initial => new()
    {
        SelectedSpellId = 0x3D,
        PendingCastSlot = -1,
        PendingTargetKind = MagicCastTargetKind.Aimed,
        ActiveCastSlot = -1,
        CurrentCasterLevel = 1,
    };

    /// <summary>Currently selected spellbook spell ID.</summary>
    public int SelectedSpellId;

    /// <summary>Pending targeted cast record index (0..7), or -1 when no cast is awaiting target confirmation.</summary>
    public int PendingCastSlot;

    /// <summary>Target selection mode for the pending player cast.</summary>
    public MagicCastTargetKind PendingTargetKind;

    /// <summary>Cast record index currently being applied.</summary>
    public int ActiveCastSlot;

    /// <summary>Effective caster level (level + 1) of the spell currently executing.</summary>
    public int CurrentCasterLevel;

    /// <summary>Flag word of the spell currently executing.</summary>
    public ushort CurrentSpellFlags;

    /// <summary>SP cost deducted by the most recent player cast.</summary>
    public int LastCastCost;

    /// <summary>Field counter used when evaluating whether all Phase B deltas reached their bounds.</summary>
    public ushort AppliedFieldCount;
}
