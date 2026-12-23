namespace ArenaRE;

/// <summary>Steps per-minute creature aura burn, active effect/disease slots, attribute drain death, and underwater breath.</summary>
[Level]
public class LevelActiveEffectStepper(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelActorBag actors,
    LevelMagicTimedFlags timedFlags)
{
    /// <summary>Returns whether the player is currently submerged in unsafe water without boat or levitation.</summary>
    public bool IsPlayerInUnsafeWater() =>
        (motor.IsInWater || motor.IsSwimming) && !motor.IsInBoat && !motor.IsLevitating;

    /// <summary>Kills the player and sets the dead status flag.</summary>
    public void KillPlayer() => LevelPlayerEffectSlotRules.KillPlayer(session.Player.Vitals, session.Player.Status);

    /// <summary>Applies nearby creature aura Magic damage within <see cref="LevelClockRules.AuraMaxRange"/>.</summary>
    public void ApplyCreatureAuras()
    {
        if (!content.IsLoaded)
            return;

        var auraTable = content.Catalog.Tables.Combat.CreatureAuraOrSpecialTable;
        var flagMasks = content.Catalog.Tables.Domains.LevelSim.RestAndVision.ElementFlagMasks;
        var player = session.Player;
        var ents = actors.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || ent.Kind != LevelEntKind.Creature || (ent.Flags & LevelEntFlags.Dead) != 0)
                continue;

            var dist = LevelClockRules.ApproxDistance(ent.Position.X - motor.Position.X, ent.Position.Y - motor.Position.Y);

            if (dist > LevelClockRules.AuraMaxRange)
                continue;

            var tableIdx = ent.CreatureTypeId - 1;

            if ((uint)tableIdx >= (uint)auraTable.Length || auraTable[tableIdx] != LevelClockRules.AuraCreatureMarker)
                continue;

            var dmg = LevelClockRules.ApplyPlayerElementalResistance(
                session.Rng,
                ElementType.Magic,
                LevelClockRules.AuraBaseDamage,
                (byte)player.Identity.RaceIndex,
                player.Attributes.Attrs256[(int)PlayerAttribute.Willpower],
                player.Vitals.Derived.Tiers.TierC,
                (byte)(player.Status.TimedSpellFlags & 0xFF),
                flagMasks);

            if (dmg == 0)
                continue;

            player.Vitals.Hp = (short)((ushort)(short)player.Vitals.Hp - (ushort)dmg);

            if (player.Vitals.Hp <= 0)
                KillPlayer();
        }
    }

    /// <summary>Steps underwater breath depletion and drowning HP loss when submerged in deep water.</summary>
    public void StepUnderwaterBreath()
    {
        var player = session.Player;

        if (player.IsDead)
            return;

        if (!IsPlayerInUnsafeWater())
        {
            if (player.Vitals.Breath < WorldPlayer.DefaultBreath)
                player.Vitals.Breath = WorldPlayer.DefaultBreath;

            return;
        }

        if ((player.Status.StatusFlags & WorldPlayer.StatusFlagParalyzed) != 0)
        {
            KillPlayer();
            return;
        }

        if (grid.GetChasmKind(motor.TileX, motor.TileY) != 2
            || (player.Status.TimedSpellFlags & LevelClockRules.TimedSpellFlagWaterBreathing) != 0)
        {
            return;
        }

        if (player.Vitals.Breath > 0)
        {
            player.Vitals.Breath = Math.Max(0, player.Vitals.Breath - LevelClockRules.DrownDrainStep);
            return;
        }

        player.Vitals.Hp -= LevelClockRules.DrownDrainStep;

        if (player.Vitals.Hp <= 0)
            KillPlayer();
    }

    /// <summary>Decrements active timed spell flag durations for the player and active creatures by one minute.</summary>
    public void TickTimedSpellFlags() => timedFlags.TickSpellFlags();

    /// <summary>Steps all active timed spell/disease/poison effect slots by one game minute.</summary>
    public void StepActiveEffectSlots()
    {
        var slots = session.Player.Attributes.ActiveEffects;
        var classDef = GetPlayerClassDef();

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (!slot.Identity.IsActive || slot.Identity.Phase == ActiveEffectSlot.FreeSentinel)
                continue;

            var isPlayerTarget = slot.Target.Offset == ActiveEffectSlot.PlayerTargetOffset
                && slot.Target.Segment == ActiveEffectSlot.PlayerTargetSegment;

            if (slot.Timing.RemainingTicks > 0)
                StepEffectPhaseA(slot, isPlayerTarget, classDef);
            else StepEffectPhaseB(slot, isPlayerTarget, classDef);
        }
    }

    /// <summary>Kills the player if any primary attribute has drained to zero.</summary>
    public void CheckAttributeDrainDeath()
    {
        var player = session.Player;

        if (player.IsDead)
            return;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (player.Attributes.Attrs256[i] == 0)
            {
                player.Status.StatusFlags |= WorldPlayer.StatusFlagDead;
                return;
            }
        }
    }

    private void StepEffectPhaseA(ActiveEffectSlot slot, bool isPlayerTarget, ClassDef? classDef)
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
                ApplyActiveEffectPhase(slot, false, classDef);

            if (slot.Timing.RemainingTicks > 0)
                return;
        }

        if (slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBHold)
            return;

        slot.Identity.Phase = 1;
        slot.Timing.RemainingTicks = 0;

        if (isPlayerTarget && slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBFreeAtOnce)
        {
            LevelPlayerEffectSlotRules.RefreshPlayerStatusFlags(
                session.Player.Attributes, session.Player.Status, slot.Identity.Flags, slot.Identity.DiseaseId >= 0, slot);
        }
    }

    private void StepEffectPhaseB(ActiveEffectSlot slot, bool isPlayerTarget, ClassDef? classDef)
    {
        if (slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBHold)
            return;

        var player = session.Player;

        if (slot.Timing.PhaseBModeOrLeft == ActiveEffectSlot.PhaseBFreeAtOnce)
        {
            LevelPlayerEffectSlotRules.ClearSlotAndRefreshFlags(
                player.Attributes, player.Status, player.Hud, slot, isPlayerTarget);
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
        var allBounded = !isPlayerTarget || ApplyActiveEffectPhase(slot, true, classDef);

        if (allBounded || slot.Timing.PhaseBModeOrLeft == 0)
        {
            LevelPlayerEffectSlotRules.ClearSlotAndRefreshFlags(
                player.Attributes, player.Status, player.Hud, slot, isPlayerTarget);
        }
    }

    private bool ApplyActiveEffectPhase(ActiveEffectSlot slot, bool restoring, ClassDef? classDef)
    {
        var player = session.Player;
        var phase = restoring ? slot.PhaseB : slot.PhaseA;
        var appliedCount = 0;
        var boundedCount = 0;

        LevelPlayerEffectSlotRules.ApplyAttributeDeltas(
            player.Attributes, slot, phase.AttrDeltas, restoring, ref appliedCount, ref boundedCount);

        if (appliedCount > 0)
            player.RecomputeDerived(classDef);

        LevelPlayerEffectSlotRules.ApplyVitalDeltas(
            player.Attributes, player.Vitals, player.Status, phase, ref appliedCount, ref boundedCount);
        return !player.IsDead && appliedCount == boundedCount;
    }

    private ClassDef? GetPlayerClassDef()
    {
        if (!content.IsLoaded)
            return null;

        var classes = content.Catalog.Characters.Classes;
        return classes[Math.Clamp(session.Player.Identity.ClassIndex, 0, classes.Count - 1)];
    }
}
