namespace ArenaRE;

/// <summary>Single timed dual-phase status or spell effect slot (16 concurrent slots).</summary>
public class ActiveEffectSlot
{
    /// <summary>Total number of concurrent timed effect slots.</summary>
    public const int SlotCount = 16;
    /// <summary>Serialized byte size of a single classic effect slot (60 bytes).</summary>
    public const int SerializedSlotBytes = 0x3C;
    /// <summary>Sentinel value marking a free effect slot state or kind.</summary>
    public const byte FreeSentinel = 0xFF;
    /// <summary>Effect kind index for attribute drain effects.</summary>
    public const byte DrainKind = 4;
    /// <summary>Effect kind index for flagless effects.</summary>
    public const byte NoFlagKind = 9;
    /// <summary>First effect kind index reserved for diseases (10 + diseaseId).</summary>
    public const byte FirstDiseaseKind = 10;
    /// <summary>Phase B sentinel: restore forever until all fields reach snapshot.</summary>
    public const ushort PhaseBForever = 0xFFFF;
    /// <summary>Phase B sentinel: free slot immediately when Phase A ends.</summary>
    public const ushort PhaseBFreeAtOnce = 0xFFFD;
    /// <summary>Phase B sentinel: hold final Phase A state indefinitely without expiring.</summary>
    public const ushort PhaseBHold = 0xFFFC;
    /// <summary>Phase B sentinel: run Phase A endlessly (non-timed diseases).</summary>
    public const ushort PhaseBEndlessA = 0xFFFB;
    /// <summary>Canonical target offset identifying the player record.</summary>
    public const ushort PlayerTargetOffset = 0x01A4;
    /// <summary>Canonical target segment identifying the player record.</summary>
    public const ushort PlayerTargetSegment = 0x3BA0;

    private readonly EffectIdentity identity = new();
    private readonly EffectTiming timing = new();
    private readonly EffectPhaseDeltas phaseA = new();
    private readonly EffectPhaseDeltas phaseB = new();
    private readonly EffectSnapshot snapshot = new();
    private EffectTargetAddress target;

    /// <summary>Gets the slot's active state, flags, kind, phase, disease, and caster level.</summary>
    public EffectIdentity Identity => identity;
    /// <summary>Gets the slot's Phase A and Phase B timers, periods, and continuation mode.</summary>
    public EffectTiming Timing => timing;
    /// <summary>Gets the Phase A per-tick attribute and vital deltas.</summary>
    public EffectPhaseDeltas PhaseA => phaseA;
    /// <summary>Gets the Phase B restoration per-tick attribute and vital deltas.</summary>
    public EffectPhaseDeltas PhaseB => phaseB;
    /// <summary>Gets the baseline attributes and vitals captured when the effect began.</summary>
    public EffectSnapshot Snapshot => snapshot;

    /// <summary>Gets a reference to the target address (player or creature magic record).</summary>
    public ref EffectTargetAddress Target => ref target;

    /// <summary>Resets this effect slot to the free sentinel state.</summary>
    public void Clear()
    {
        identity.Clear();
        timing.Clear();
        phaseA.Clear();
        phaseB.Clear();
        snapshot.Clear();
        target = default;
    }
}
