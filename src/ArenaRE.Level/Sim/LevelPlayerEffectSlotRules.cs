namespace ArenaRE;

/// <summary>
/// Pure attribute/vital delta application and status-flag reconciliation for player <see cref="ActiveEffectSlot"/> arrays.
/// </summary>
public static class LevelPlayerEffectSlotRules
{
    /// <summary>Zeroes player HP and sets the dead status flag.</summary>
    public static void KillPlayer(PlayerVitals vitals, PlayerStatusState status)
    {
        vitals.Hp = 0;
        status.StatusFlags |= WorldPlayer.StatusFlagDead;
    }

    /// <summary>Applies Phase A or B attribute deltas to <paramref name="attributes"/> and updates applied/bounded counts.</summary>
    public static void ApplyAttributeDeltas(
        PlayerAttributeSet attributes,
        ActiveEffectSlot slot,
        sbyte[] deltas,
        bool restoring,
        ref int appliedCount,
        ref int boundedCount)
    {
        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var scaled = ArenaRng.ScalePercentTo256Signed(deltas[i]);

            if (scaled == 0)
                continue;

            appliedCount++;
            var bound = restoring ? slot.Snapshot.BaseAttrSnapshots[i] : (scaled > 0 ? 255 : 0);
            var candidate = attributes.Attrs256[i] + scaled;
            var hitBound = (scaled > 0 && candidate >= bound) || (scaled < 0 && candidate <= bound);
            attributes.Attrs256[i] = (byte)Math.Clamp(hitBound ? bound : candidate, 0, 255);

            if (hitBound)
                boundedCount++;
        }
    }

    /// <summary>Applies Phase A or B SP, fatigue, Magic Shield, and HP deltas to player vitals.</summary>
    public static void ApplyVitalDeltas(
        PlayerAttributeSet attributes,
        PlayerVitals vitals,
        PlayerStatusState status,
        EffectPhaseDeltas phase,
        ref int appliedCount,
        ref int boundedCount)
    {
        if (phase.SpDelta != 0)
        {
            var spBound = phase.SpDelta < 0 ? 0 : vitals.MaxSp;
            vitals.Sp = ApplyBoundedDelta(vitals.Sp, phase.SpDelta, spBound, ref appliedCount, ref boundedCount);
        }

        var fatDelta = phase.FatigueDelta << 6;

        if (fatDelta != 0)
        {
            var bound = fatDelta > 0 ? attributes.ComputeRestFatigueLimit() : 0;
            vitals.Fatigue = ApplyBoundedDelta(vitals.Fatigue, fatDelta, bound, ref appliedCount, ref boundedCount);
        }

        if (phase.HpDelta == 0)
            return;

        var effectiveDelta = (int)phase.HpDelta;

        if (effectiveDelta < 0 && vitals.MagicShield > 0)
        {
            var absorbed = Math.Min(vitals.MagicShield, -effectiveDelta);
            vitals.MagicShield -= absorbed;
            effectiveDelta += absorbed;
        }

        if (effectiveDelta == 0)
            return;

        var hpBound = effectiveDelta < 0 ? 0 : vitals.MaxHp;
        vitals.Hp = ApplyBoundedDelta(vitals.Hp, effectiveDelta, hpBound, ref appliedCount, ref boundedCount);

        if (vitals.Hp <= 0)
            KillPlayer(vitals, status);
    }

    /// <summary>Clears <paramref name="slot"/>, marks HUD portrait dirty, and refreshes player status flags.</summary>
    public static void ClearSlotAndRefreshFlags(
        PlayerAttributeSet attributes,
        PlayerStatusState status,
        PlayerHudAndDrinkState hud,
        ActiveEffectSlot slot,
        bool isPlayerTarget)
    {
        var clearedFlags = slot.Identity.Flags;
        var wasDisease = slot.Identity.DiseaseId >= 0;
        slot.Clear();
        hud.HudPortraitDirty = true;

        if (isPlayerTarget)
            RefreshPlayerStatusFlags(attributes, status, clearedFlags, wasDisease, null);
    }

    /// <summary>Reconciles player status flags and active disease ID across remaining active player effect slots.</summary>
    public static void RefreshPlayerStatusFlags(
        PlayerAttributeSet attributes,
        PlayerStatusState status,
        ushort clearedFlags,
        bool wasDisease,
        ActiveEffectSlot? excludedSlot)
    {
        var slots = attributes.ActiveEffects;
        ushort remainingFlags = 0;
        var activeDisease = -1;

        for (var i = 0; i < slots.Length; i++)
        {
            if (!slots[i].Identity.IsActive || (excludedSlot != null && ReferenceEquals(slots[i], excludedSlot)))
                continue;

            if (slots[i].Target.Offset != ActiveEffectSlot.PlayerTargetOffset
                || slots[i].Target.Segment != ActiveEffectSlot.PlayerTargetSegment)
            {
                continue;
            }

            remainingFlags |= slots[i].Identity.Flags;

            if (activeDisease < 0 && slots[i].Identity.DiseaseId >= 0)
                activeDisease = slots[i].Identity.DiseaseId;
        }

        var toClear = (ushort)(clearedFlags & ~remainingFlags);
        status.StatusFlags = (ushort)(status.StatusFlags & ~toClear);

        if (wasDisease)
            status.ActiveDiseaseId = activeDisease;
    }

    private static int ApplyBoundedDelta(int value, int delta, int bound, ref int appliedCount, ref int boundedCount)
    {
        appliedCount++;
        var next = value + delta;
        var hitBound = (delta > 0 && next >= bound) || (delta < 0 && next <= bound);

        if (hitBound)
            boundedCount++;

        return hitBound ? bound : next;
    }
}
