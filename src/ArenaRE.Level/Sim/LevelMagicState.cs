namespace ArenaRE;

/// <summary>Shared level-scoped magic runtime state holding cast records, timers, world counters, and events.</summary>
[Level]
public class LevelMagicState
{
    private readonly MagicCastSnapshot[] castRecords = new MagicCastSnapshot[LevelMagicConstants.CastRecordCount];
    private readonly MagicPlayerTimers playerTimers = new();
    private readonly MagicTargetLists targets = new();
    private readonly MagicEventHub events = new();
    private MagicCastCounters cast = MagicCastCounters.Initial;
    private MagicWorldCounters world;
    private MagicRuntimeFlags flags;
    private string lastEffectMessage = string.Empty;

    /// <summary>Gets the 8-slot in-flight cast record table.</summary>
    public MagicCastSnapshot[] CastRecords => castRecords;

    /// <summary>Gets player timed-spell duration/strength arrays, refcounts, and creature ID allocator.</summary>
    public MagicPlayerTimers PlayerTimers => playerTimers;

    /// <summary>Gets the active and reflected spell target lists.</summary>
    public MagicTargetLists Targets => targets;

    /// <summary>Gets the visual and UI notification event hub.</summary>
    public MagicEventHub Events => events;

    /// <summary>Gets or sets the latest formatted active status effect banner text.</summary>
    public string LastEffectMessage
    {
        get => lastEffectMessage;
        set => lastEffectMessage = value;
    }

    /// <summary>Gets or sets a pending spellbook cast error message awaiting modal display.</summary>
    public string? PendingCastErrorMessage
    {
        get => events.PendingCastErrorMessage;
        set => events.PendingCastErrorMessage = value;
    }

    /// <summary>Consumes and clears any pending spellbook cast error message.</summary>
    public string? ConsumePendingCastErrorMessage() => events.ConsumePendingCastErrorMessage();

    /// <summary>Gets or sets whether a scheduled city guard encounter timer has fired.</summary>
    public bool GuardAlertPending
    {
        get => (flags & MagicRuntimeFlags.GuardAlertPending) != 0;
        set => SetFlag(MagicRuntimeFlags.GuardAlertPending, value);
    }

    /// <summary>Gets or sets whether the player's weapon was drawn before targeting a spell.</summary>
    public bool SavedWeaponDrawn
    {
        get => (flags & MagicRuntimeFlags.SavedWeaponDrawn) != 0;
        set => SetFlag(MagicRuntimeFlags.SavedWeaponDrawn, value);
    }

    /// <summary>Gets or sets whether weapon hands are currently lowered for spell targeting.</summary>
    public bool HandsLowered
    {
        get => (flags & MagicRuntimeFlags.HandsLowered) != 0;
        set => SetFlag(MagicRuntimeFlags.HandsLowered, value);
    }

    /// <summary>Gets or sets whether Phase B attribute restoration clamping is currently active.</summary>
    public bool RestoringPhaseB
    {
        get => (flags & MagicRuntimeFlags.RestoringPhaseB) != 0;
        set => SetFlag(MagicRuntimeFlags.RestoringPhaseB, value);
    }

    /// <summary>Gets or sets whether dropping an item at the player's current square loses it.</summary>
    public bool DropLostAtCurrentTile
    {
        get => (flags & MagicRuntimeFlags.DropLostAtCurrentTile) != 0;
        set => SetFlag(MagicRuntimeFlags.DropLostAtCurrentTile, value);
    }

    /// <summary>Gets a mutable reference to cast slot counters and active spell metadata.</summary>
    public ref MagicCastCounters Cast => ref cast;

    /// <summary>Gets a mutable reference to world spell charge counters and tick timers.</summary>
    public ref MagicWorldCounters World => ref world;

    /// <summary>Consumes and clears whether a scheduled city guard encounter timer has expired.</summary>
    public bool ConsumePendingGuardAlert()
    {
        var alerted = GuardAlertPending;
        GuardAlertPending = false;
        return alerted;
    }

    /// <summary>Allocates the first free cast record slot (0..7) with the in-use bit set, or -1 if full.</summary>
    public int AllocateCastRecord()
    {
        for (var i = 0; i < LevelMagicConstants.CastRecordCount; i++)
        {
            if ((castRecords[i].Flags & LevelMagicConstants.CastFlagInUse) == 0)
            {
                castRecords[i] = new() { Flags = LevelMagicConstants.CastFlagInUse };
                return i;
            }
        }

        return -1;
    }

    /// <summary>Clears all cast record in-use flags and active targets.</summary>
    public void ClearInFlightCasts()
    {
        for (var i = 0; i < castRecords.Length; i++)
            castRecords[i].Flags = (ushort)(castRecords[i].Flags & ~LevelMagicConstants.CastFlagInUse);

        targets.Active.Clear();
    }

    private void SetFlag(MagicRuntimeFlags flag, bool value)
    {
        if (value)
            flags |= flag;
        else
            flags &= ~flag;
    }
}
