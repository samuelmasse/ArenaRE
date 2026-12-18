namespace ArenaRE;

/// <summary>Player experience, gold, active status/spell bitflags, encumbrance, blessing, and disease index.</summary>
public class PlayerStatusState
{
    private uint xp;
    private bool pendingLevelCheck;
    private uint gold;
    private ushort statusFlags;
    private ushort timedSpellFlags;
    private byte encumbranceByte;
    private int blessingBonus;
    private int activeDiseaseId = -1;

    /// <summary>Gets or sets the temple blessing combat and defense bonus word.</summary>
    public int BlessingBonus
    {
        get => blessingBonus;
        set => blessingBonus = Math.Max(0, value);
    }

    /// <summary>Gets a reference to total experience points.</summary>
    public ref uint Xp => ref xp;
    /// <summary>Gets a reference to whether a deferred XP level-up check is pending.</summary>
    public ref bool PendingLevelCheck => ref pendingLevelCheck;
    /// <summary>Gets a reference to carried gold pieces.</summary>
    public ref uint Gold => ref gold;
    /// <summary>Gets a reference to active status bitflags.</summary>
    public ref ushort StatusFlags => ref statusFlags;
    /// <summary>Gets a reference to active timed spell bitflags.</summary>
    public ref ushort TimedSpellFlags => ref timedSpellFlags;
    /// <summary>Gets a reference to the 0..255 encumbrance walk-speed scaling byte.</summary>
    public ref byte EncumbranceByte => ref encumbranceByte;
    /// <summary>Gets a reference to the active 0..13 disease index (-1 when healthy).</summary>
    public ref int ActiveDiseaseId => ref activeDiseaseId;

    /// <summary>Adds <paramref name="xpDelta"/> to experience points with wrapping 32-bit math and flags a level check.</summary>
    public void AwardXp(uint xpDelta)
    {
        xp += xpDelta;
        pendingLevelCheck = true;
    }

    /// <summary>Awards quest XP scaled by <c>(level + 1) * xpPerLevel</c> with the classic 200 XP minimum floor.</summary>
    public ushort AwardQuestXp(int level, ushort xpPerLevel)
    {
        var raw = (ushort)((level + 1) * xpPerLevel);
        var clamped = Math.Max(WorldPlayer.MinQuestXpReward, raw);
        AwardXp(clamped);
        return clamped;
    }

    /// <summary>Resets all progression, currency, flag, and disease state.</summary>
    public void Reset()
    {
        xp = 0;
        pendingLevelCheck = false;
        gold = 0;
        statusFlags = 0;
        timedSpellFlags = 0;
        encumbranceByte = 0;
        blessingBonus = 0;
        activeDiseaseId = -1;
    }
}
