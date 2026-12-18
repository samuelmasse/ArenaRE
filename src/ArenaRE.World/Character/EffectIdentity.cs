namespace ArenaRE;

/// <summary>Classification, status mask, disease index, and phase identity for an active timed effect slot.</summary>
public class EffectIdentity
{
    private bool isActive;
    private ushort flags;
    private byte effectKind = ActiveEffectSlot.FreeSentinel;
    private byte subKind;
    private byte phase = ActiveEffectSlot.FreeSentinel;
    private int diseaseId = -1;
    private int casterLevel;

    /// <summary>Gets a reference to whether this effect slot is currently active.</summary>
    public ref bool IsActive => ref isActive;
    /// <summary>Gets a reference to the status flag bitmask applied by this effect.</summary>
    public ref ushort Flags => ref flags;
    /// <summary>Gets a reference to the effect kind byte (0..8 standard, 9 flagless, 10+ disease, 0xFF free).</summary>
    public ref byte EffectKind => ref effectKind;
    /// <summary>Gets a reference to the secondary effect or spell sub-kind identifier.</summary>
    public ref byte SubKind => ref subKind;
    /// <summary>Gets a reference to the active phase state byte (0 = Phase A, 1 = Phase B, 0xFF = free).</summary>
    public ref byte Phase => ref phase;
    /// <summary>Gets a reference to the 0..13 disease index when active, or -1 if not a disease.</summary>
    public ref int DiseaseId => ref diseaseId;
    /// <summary>Gets a reference to the caster level recorded for resistance and duration scaling.</summary>
    public ref int CasterLevel => ref casterLevel;

    /// <summary>Resets all identity fields to the free sentinel state.</summary>
    public void Clear()
    {
        isActive = false;
        flags = 0;
        effectKind = ActiveEffectSlot.FreeSentinel;
        subKind = 0;
        phase = ActiveEffectSlot.FreeSentinel;
        diseaseId = -1;
        casterLevel = 0;
    }
}
