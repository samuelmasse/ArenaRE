namespace ArenaRE;

/// <summary>Summary metadata for an active disease affliction on the player.</summary>
/// <param name="DiseaseId">0..13 disease index (-1 if none).</param>
/// <param name="EffectSlotIndex">0..15 slot index inside <see cref="PlayerAttributeSet.ActiveEffects"/> (-1 if unassigned).</param>
/// <param name="ContractedAtMinute">Game clock minute when the disease was contracted.</param>
/// <param name="PeriodMinutes">Drain tick period in game minutes.</param>
/// <param name="DurationDays">Total disease duration in days for timed diseases (0 for endless diseases).</param>
/// <param name="IsTimed">Whether the disease naturally expires after <paramref name="DurationDays"/>.</param>
public readonly record struct PlayerActiveDisease(
    int DiseaseId,
    int EffectSlotIndex,
    uint ContractedAtMinute,
    int PeriodMinutes,
    int DurationDays,
    bool IsTimed)
{
    /// <summary>Gets the display name of this disease.</summary>
    public string DisplayName =>
        (uint)DiseaseId < (uint)ArenaCatalogs.DiseaseNames.Count ? ArenaCatalogs.DiseaseNames[DiseaseId] : string.Empty;
}
