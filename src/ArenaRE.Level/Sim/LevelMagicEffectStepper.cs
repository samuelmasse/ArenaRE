namespace ArenaRE;

/// <summary>Advances the 16 dual-phase active effect slots across Phase A pulses and Phase B restoration.</summary>
[Level]
public class LevelMagicEffectStepper(
    WorldSession session,
    LevelMagicState state,
    LevelMagicTargetAccess targets,
    LevelMagicResistAndVitals vitals,
    LevelMagicEffectSlots effects)
{
    /// <summary>Advances all 16 active effect slots by one Tamriel minute.</summary>
    public void TickEffects()
    {
        for (var i = 0; i < ActiveEffectSlot.SlotCount; i++)
            TickEffectSlot(i);
    }

    private void TickEffectSlot(int slotIndex)
    {
        var slot = session.Player.Attributes.ActiveEffects[slotIndex];

        if (!slot.Identity.IsActive || slot.Identity.Phase == ActiveEffectSlot.FreeSentinel)
            return;

        if (!targets.TryResolveSlotTarget(slot, out _))
        {
            if (slot.Target.Segment != LevelMagicConstants.CreatureTargetSegment)
            {
                targets.ClearEffectSlot(slotIndex);
                return;
            }
        }

        if (slot.Timing.RemainingTicks != 0)
            TickEffectPhaseA(slotIndex);
        else TickEffectPhaseB(slotIndex);
    }

    private void TickEffectPhaseA(int slotIndex)
    {
        state.RestoringPhaseB = false;
        var slot = session.Player.Attributes.ActiveEffects[slotIndex];
        var ended = false;

        if (slot.Timing.PhaseBModeOrLeft != ActiveEffectSlot.PhaseBEndlessA)
        {
            slot.Timing.RemainingTicks = (ushort)(slot.Timing.RemainingTicks - 1);
            ended = slot.Timing.RemainingTicks == 0;
        }

        if (!ended)
        {
            slot.Timing.TimerMinutes = (ushort)(slot.Timing.TimerMinutes - 1);

            if (slot.Timing.TimerMinutes != 0)
                return;

            slot.Timing.TimerMinutes = slot.Timing.PeriodMinutes;
            slot.Identity.Phase = (byte)(slot.Identity.Phase + 1);
            ApplyPhaseBlock(slotIndex, false);

            if (slot.Timing.RemainingTicks != 0)
                return;
        }

        if (slot.Timing.PhaseBModeOrLeft != ActiveEffectSlot.PhaseBHold)
            effects.EndEffectSlot(slotIndex);
    }

    private void TickEffectPhaseB(int slotIndex)
    {
        var slot = session.Player.Attributes.ActiveEffects[slotIndex];

        if (slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBHold)
        {
            state.RestoringPhaseB = false;
            return;
        }

        state.RestoringPhaseB = true;
        var shouldClear = slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBFreeAtOnce;

        if (!shouldClear)
        {
            var pulseNow = slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBForever;

            if (!pulseNow)
            {
                slot.Timing.PhaseBModeOrLeft = (ushort)(slot.Timing.PhaseBModeOrLeft - 1);
                slot.Timing.PhaseBTimerMinutes = (ushort)(slot.Timing.PhaseBTimerMinutes - 1);
                pulseNow = slot.Timing.PhaseBTimerMinutes == 0;
            }

            if (pulseNow)
            {
                slot.Timing.PhaseBTimerMinutes = slot.Timing.PhaseBPeriodMinutes;
                slot.Identity.Phase = (byte)(slot.Identity.Phase + 1);
                var (allBounded, killed) = ApplyPhaseBlock(slotIndex, true);
                shouldClear = allBounded || killed || slot.Timing.PhaseBModeOrLeft == 0;
            }
        }

        if (shouldClear)
            targets.ClearEffectSlot(slotIndex);

        state.RestoringPhaseB = false;
    }

    private (bool AllBounded, bool TargetKilled) ApplyPhaseBlock(int slotIndex, bool isPhaseB)
    {
        state.Cast.AppliedFieldCount = 0;
        ushort boundedCount = 0;
        var slot = session.Player.Attributes.ActiveEffects[slotIndex];

        if (!targets.TryResolveSlotTarget(slot, out var target))
            return (true, false);

        var deltas = isPhaseB ? slot.PhaseB.AttrDeltas : slot.PhaseA.AttrDeltas;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var updated = LevelMagicEffectMath.ApplyAttributeDelta(
                deltas[i],
                slot.Snapshot.BaseAttrSnapshots[i],
                targets.GetAttr(target, i),
                state.RestoringPhaseB,
                ref state.Cast.AppliedFieldCount,
                ref boundedCount);
            targets.SetAttr(target, i, updated);
        }

        targets.RecomputeDerived(target);
        ApplyPhaseSpAndFatigue(slot, target, isPhaseB, ref boundedCount);
        var killed = ApplyPhaseHpDelta(slot, target, isPhaseB, ref boundedCount);
        return (state.Cast.AppliedFieldCount == boundedCount, killed);
    }

    private void ApplyPhaseSpAndFatigue(
        ActiveEffectSlot slot, MagicSpellTarget target, bool isPhaseB, ref ushort boundedCount)
    {
        var deltaSp = isPhaseB ? slot.PhaseB.SpDelta : slot.PhaseA.SpDelta;

        if (deltaSp != 0)
        {
            var bound = deltaSp < 0 ? (ushort)0 : (ushort)targets.GetMaxSp(target);
            var clamped = LevelMagicEffectMath.ClampEffectValue(
                (uint)(targets.GetSp(target) + deltaSp),
                bound,
                (ushort)deltaSp,
                ref state.Cast.AppliedFieldCount,
                ref boundedCount);
            targets.SetSp(target, clamped);
        }

        var rawFat = isPhaseB ? slot.PhaseB.FatigueDelta : slot.PhaseA.FatigueDelta;
        var fatDelta32 = (uint)(int)rawFat << 6;
        var fatDir = (ushort)(fatDelta32 & 0xFFFFu);

        if (fatDir != 0)
        {
            ushort bound = (short)fatDir > 0
                ? (ushort)((targets.GetAttr(target, 0) + targets.GetAttr(target, 5)) << 6)
                : (ushort)0;
            var clamped = LevelMagicEffectMath.ClampEffectValue(
                (uint)targets.GetFatigue(target) + fatDelta32,
                bound,
                fatDir,
                ref state.Cast.AppliedFieldCount,
                ref boundedCount);
            targets.SetFatigue(target, clamped);
        }
    }

    private bool ApplyPhaseHpDelta(
        ActiveEffectSlot slot, MagicSpellTarget target, bool isPhaseB, ref ushort boundedCount)
    {
        var deltaHp = isPhaseB ? slot.PhaseB.HpDelta : slot.PhaseA.HpDelta;

        if (deltaHp == 0)
            return false;

        if (deltaHp < 0 && targets.GetMagicShield(target) != 0)
            deltaHp = (short)(0 - vitals.AbsorbShieldDamage(target, (ushort)(0 - deltaHp)));

        var flags = targets.GetStatusFlags(target);

        if ((flags & LevelMagicConstants.StatusFlagDrainsMax) != 0
            && (flags & LevelMagicConstants.StatusFlagPlayerLike) == 0)
        {
            return ApplyDrainsMaxHpDelta(target, deltaHp);
        }

        var bound = deltaHp < 0 ? (ushort)0 : (ushort)targets.GetMaxHp(target);
        var clampedHp = LevelMagicEffectMath.ClampEffectValue(
            (uint)(targets.GetHp(target) + deltaHp),
            bound,
            (ushort)deltaHp,
            ref state.Cast.AppliedFieldCount,
            ref boundedCount);
        targets.SetHp(target, clampedHp);

        if (clampedHp != 0)
        {
            if ((flags & LevelMagicConstants.StatusFlagCreature) != 0)
                vitals.CheckRecordVitals(target);

            return false;
        }

        if ((flags & LevelMagicConstants.StatusFlagPlayerLike) == 0)
            vitals.CheckRecordVitals(target);
        else vitals.HandlePlayerDied();

        state.Cast.AppliedFieldCount = boundedCount;
        boundedCount = (ushort)(boundedCount - 1);
        return true;
    }

    private bool ApplyDrainsMaxHpDelta(MagicSpellTarget target, short deltaHp)
    {
        if (deltaHp < 0)
            targets.SetMaxHp(target, (short)(targets.GetMaxHp(target) + deltaHp));

        var nextHp = (short)(targets.GetHp(target) + deltaHp);
        var maxHp = targets.GetMaxHp(target);
        targets.SetHp(target, deltaHp >= 0 && nextHp > maxHp ? (short)maxHp : nextHp);
        return vitals.CheckRecordVitals(target);
    }
}
