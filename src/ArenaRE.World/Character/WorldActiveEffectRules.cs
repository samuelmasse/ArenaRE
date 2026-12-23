namespace ArenaRE;

/// <summary>Pure per-minute player timed-spell, active-effect, and attribute-drain death stepping during overland travel.</summary>
public static class WorldActiveEffectRules
{
    /// <summary>Advances player timed spell flags, active effect slots, and attribute-drain death checks by one game minute.</summary>
    public static void StepTravelMinute(WorldPlayer player, ClassDef? classDef)
    {
        if (player.IsDead)
            return;

        TickPlayerTimedSpellFlags(player);
        StepActiveEffectSlots(player, classDef);
        CheckAttributeDrainDeath(player);
    }

    private static void TickPlayerTimedSpellFlags(WorldPlayer player)
    {
        var flags = player.Status.TimedSpellFlags;

        if (flags == 0)
            return;

        var durations = player.SpellTimers.TimedDurations;

        for (var bit = 0; bit < PlayerSpellTimers.TimedFlagBitCount; bit++)
        {
            var mask = (ushort)(1 << bit);

            if ((flags & mask) == 0)
            {
                durations[bit] = 0;
                continue;
            }

            var timer = durations[bit];
            var expired = timer == 0;

            if (!expired)
            {
                timer--;
                durations[bit] = timer;
                expired = timer == 0;
            }

            if (expired)
            {
                player.Status.TimedSpellFlags = (ushort)(player.Status.TimedSpellFlags & ~mask);
                player.Hud.HudPortraitDirty = true;
            }
        }
    }

    private static void StepActiveEffectSlots(WorldPlayer player, ClassDef? classDef)
    {
        var slots = player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (!slot.Identity.IsActive || slot.Identity.Phase == ActiveEffectSlot.FreeSentinel)
                continue;

            var isPlayerTarget = slot.Target.Offset == ActiveEffectSlot.PlayerTargetOffset
                && slot.Target.Segment == ActiveEffectSlot.PlayerTargetSegment;

            if (slot.Timing.RemainingTicks > 0)
                StepPhaseA(player, slot, isPlayerTarget, classDef);
            else
                StepPhaseB(player, slot, isPlayerTarget, classDef);
        }
    }

    private static void CheckAttributeDrainDeath(WorldPlayer player)
    {
        if (player.IsDead)
            return;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (player.Attributes.Attrs256[i] == 0)
            {
                KillPlayer(player);
                return;
            }
        }
    }

    private static void StepPhaseA(WorldPlayer player, ActiveEffectSlot slot, bool isPlayerTarget, ClassDef? classDef)
    {
        var ended = false;

        if (slot.Timing.PhaseBModeOrLeft != ActiveEffectSlot.PhaseBEndlessA)
        {
            slot.Timing.RemainingTicks--;
            ended = slot.Timing.RemainingTicks == 0;
        }

        if (!ended)
        {
            var nextTimer = (ushort)(slot.Timing.TimerMinutes - 1);
            slot.Timing.TimerMinutes = nextTimer;

            if (nextTimer != 0)
                return;

            slot.Timing.TimerMinutes = (ushort)slot.Timing.PeriodMinutes;

            if (isPlayerTarget)
                ApplyPhase(player, slot, false, classDef);

            if (slot.Timing.RemainingTicks > 0)
                return;
        }

        if (slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBHold)
            return;

        slot.Identity.Phase = 1;
        slot.Timing.RemainingTicks = 0;

        if (isPlayerTarget && slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBFreeAtOnce)
            RefreshFlags(player, slot);
    }

    private static void StepPhaseB(WorldPlayer player, ActiveEffectSlot slot, bool isPlayerTarget, ClassDef? classDef)
    {
        if (slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBHold)
            return;

        if (slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBFreeAtOnce)
        {
            ClearSlotAndRefreshFlags(player, slot, isPlayerTarget);
            return;
        }

        var pulseNow = slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBForever;

        if (!pulseNow)
        {
            slot.Timing.PhaseBModeOrLeft = (ushort)(slot.Timing.PhaseBModeOrLeft - 1);
            var nextTimer = (ushort)(slot.Timing.PhaseBTimerMinutes - 1);
            slot.Timing.PhaseBTimerMinutes = nextTimer;
            pulseNow = nextTimer == 0;
        }

        if (!pulseNow)
            return;

        slot.Timing.PhaseBTimerMinutes = (ushort)slot.Timing.PhaseBPeriodMinutes;
        var allBounded = !isPlayerTarget || ApplyPhase(player, slot, true, classDef);

        if (allBounded || slot.Timing.PhaseBModeOrLeft == 0)
            ClearSlotAndRefreshFlags(player, slot, isPlayerTarget);
    }

    private static bool ApplyPhase(WorldPlayer player, ActiveEffectSlot slot, bool restoring, ClassDef? classDef)
    {
        var phase = restoring ? slot.PhaseB : slot.PhaseA;
        var appliedCount = 0;
        var boundedCount = 0;
        ApplyAttributeDeltas(player, slot, phase.AttrDeltas, restoring, classDef, ref appliedCount, ref boundedCount);
        ApplyVitalDeltas(player, phase, ref appliedCount, ref boundedCount);
        return !player.IsDead && appliedCount == boundedCount;
    }

    private static void ApplyAttributeDeltas(
        WorldPlayer player,
        ActiveEffectSlot slot,
        sbyte[] deltas,
        bool restoring,
        ClassDef? classDef,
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
            var candidate = player.Attributes.Attrs256[i] + scaled;
            var hitBound = (scaled > 0 && candidate >= bound) || (scaled < 0 && candidate <= bound);
            player.Attributes.Attrs256[i] = (byte)Math.Clamp(hitBound ? bound : candidate, 0, 255);

            if (hitBound)
                boundedCount++;
        }

        if (appliedCount > 0)
            player.RecomputeDerived(classDef);
    }

    private static void ApplyVitalDeltas(WorldPlayer player, EffectPhaseDeltas phase, ref int appliedCount, ref int boundedCount)
    {
        if (phase.SpDelta != 0)
        {
            var spBound = phase.SpDelta < 0 ? 0 : player.Vitals.MaxSp;
            player.Vitals.Sp = ApplyBoundedDelta(player.Vitals.Sp, phase.SpDelta, spBound, ref appliedCount, ref boundedCount);
        }

        var fatDelta = phase.FatigueDelta << 6;

        if (fatDelta != 0)
        {
            var bound = fatDelta > 0 ? player.Attributes.ComputeRestFatigueLimit() : 0;
            player.Vitals.Fatigue = ApplyBoundedDelta(player.Vitals.Fatigue, fatDelta, bound, ref appliedCount, ref boundedCount);
        }

        if (phase.HpDelta == 0)
            return;

        var effectiveDelta = (int)phase.HpDelta;

        if (effectiveDelta < 0 && player.Vitals.MagicShield > 0)
        {
            var absorbed = Math.Min(player.Vitals.MagicShield, -effectiveDelta);
            player.Vitals.MagicShield -= absorbed;
            effectiveDelta += absorbed;
        }

        if (effectiveDelta == 0)
            return;

        var hpBound = effectiveDelta < 0 ? 0 : player.Vitals.MaxHp;
        player.Vitals.Hp = ApplyBoundedDelta(player.Vitals.Hp, effectiveDelta, hpBound, ref appliedCount, ref boundedCount);

        if (player.Vitals.Hp <= 0)
            KillPlayer(player);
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

    private static void ClearSlotAndRefreshFlags(WorldPlayer player, ActiveEffectSlot slot, bool isPlayerTarget)
    {
        var clearedFlags = slot.Identity.Flags;
        var wasDisease = slot.Identity.DiseaseId >= 0;
        slot.Clear();
        player.Hud.HudPortraitDirty = true;

        if (isPlayerTarget)
            RefreshFlagsCore(player, null, clearedFlags, wasDisease);
    }

    private static void RefreshFlags(WorldPlayer player, ActiveEffectSlot endingSlot) =>
        RefreshFlagsCore(player, endingSlot, endingSlot.Identity.Flags, endingSlot.Identity.DiseaseId >= 0);

    private static void RefreshFlagsCore(WorldPlayer player, ActiveEffectSlot? excludedSlot, ushort clearedFlags, bool wasDisease)
    {
        var slots = player.Attributes.ActiveEffects;
        ushort remainingFlags = 0;
        var activeDisease = -1;

        for (var i = 0; i < slots.Length; i++)
        {
            if (!slots[i].Identity.IsActive || ReferenceEquals(slots[i], excludedSlot))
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
        player.Status.StatusFlags = (ushort)(player.Status.StatusFlags & ~toClear);

        if (wasDisease)
            player.Status.ActiveDiseaseId = activeDisease;
    }

    private static void KillPlayer(WorldPlayer player)
    {
        player.Vitals.Hp = 0;
        player.Status.StatusFlags |= WorldPlayer.StatusFlagDead;
    }
}
