namespace ArenaRE;

/// <summary>Executes affliction and continuous-drain spell opcodes and spell success rolls.</summary>
[Level]
public class LevelMagicAfflictionOpcodes(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelMagicTargetAccess targets,
    LevelMagicResistAndVitals vitals,
    LevelMagicEffectSlots effects)
{
    /// <summary>Rolls spell success percentage and displays feedback when the high product word matches player offset.</summary>
    public (bool Succeeded, ushort ProductHi)? RollSpellSuccess(SpellDefinition spell, int slot, int casterLevel)
    {
        var scaled = LevelMagicRules.ScaleCasterLevel(spell, slot, casterLevel);

        if (scaled == null)
            return null;

        var product = (uint)scaled.Value * spell.BaseMax[slot];
        var productHi = (ushort)(product >> 16);
        var chance = (ushort)((product & 0xFFFFu) + spell.BaseMin[slot]);
        var succeeded = LevelMagicRules.RollPercent(session.Rng) < chance;

        if (productHi == ActiveEffectSlot.PlayerTargetOffset)
        {
            if (succeeded)
                ShowSpellSucceeded();
            else
                ShowSpellFailed();
        }

        return (succeeded, productHi);
    }

    /// <summary>Opcode 0: Curse, Poison DOT, Paralyze, Drain Attributes, or Instant Death Flag.</summary>
    public bool ApplyAffliction(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel) =>
        sub switch
        {
            0 => ApplyCurse(target, spell, slot, casterLevel),
            1 => ApplyPoisonDot(target, spell, slot, casterLevel),
            2 => ApplyParalyze(target, spell, slot, casterLevel),
            3 => ApplyDrainAttributes(target, spell, slot, casterLevel),
            4 => ApplyDeathFlag(target, spell, slot, casterLevel),
            _ => false,
        };

    /// <summary>Opcode 1: Burn, Drain Fatigue, or Drain SP damage-over-time.</summary>
    public bool ApplyContinuousDrain(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel)
    {
        var parms = LevelMagicRules.BuildDotEffectParams(session.Rng, spell, slot, casterLevel);

        if (parms == null)
            return false;

        var p = parms.Value;

        if (sub == 0)
        {
            var (remaining, signMask) = vitals.AbsorbMagicShieldWithSign(target, (short)p.Amount);
            var resisted = vitals.ApplyElementalResistance(target, remaining, spell.Element);
            var res = effects.ApplyEffect(
                target, LevelMagicConstants.StatusFlagTempEffect, spell.Element, signMask, p.PeriodB, p.LeftB);

            if (res.Status == MagicApplyEffectStatus.Applied && res.SlotIndex >= 0)
                session.Player.Attributes.ActiveEffects[res.SlotIndex].PhaseA.HpDelta = resisted;

            return true;
        }

        if (sub == 1)
        {
            var res = effects.ApplyEffect(
                target, LevelMagicConstants.StatusFlagTempEffect, p.PeriodA, p.DurationA, p.PeriodB, p.LeftB);
            var scaledFatigue = (short)(ushort)(p.Amount << 6);

            if ((p.Amount & 0x0400) == 0 && res.SlotIndex >= 0)
                session.Player.Attributes.ActiveEffects[res.SlotIndex].PhaseA.FatigueDelta = scaledFatigue;

            return true;
        }

        if (sub == 2)
        {
            var res = effects.ApplyEffect(
                target, LevelMagicConstants.StatusFlagTempEffect, p.PeriodA, p.DurationA, p.PeriodB, p.LeftB);

            if (res.Status == MagicApplyEffectStatus.Applied && res.SlotIndex >= 0)
                session.Player.Attributes.ActiveEffects[res.SlotIndex].PhaseA.SpDelta = (short)p.Amount;

            return true;
        }

        return false;
    }

    private bool ApplyCurse(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var (ok, parms) = BuildTimedStatEffectParams(spell, slot, casterLevel);

        if (!ok || parms == null)
            return ok;

        if ((targets.GetStatusFlags(target) & LevelMagicConstants.StatusFlagPlayerLike) != 0)
        {
            var pick = session.Rng.RollExclusive(14);
            var diseaseId = content.Catalog.Tables.Domains.LevelSim.RestAndVision.CurseDiseaseIds[pick];
            effects.ApplyDisease(target, diseaseId);
            return true;
        }

        var p = parms.Value;
        var res = effects.ApplyEffect(target, LevelMagicConstants.StatusFlagDisease, p.PeriodA, p.DurationA, p.PeriodB, p.LeftB);

        if (res.Status == MagicApplyEffectStatus.Applied && res.SlotIndex >= 0)
        {
            var delta = (sbyte)(byte)(p.Amount & 0xFF);
            var effSlot = session.Player.Attributes.ActiveEffects[res.SlotIndex];
            effSlot.PhaseA.AttrDeltas[0] = delta;
            effSlot.PhaseA.AttrDeltas[3] = delta;
            effSlot.PhaseA.AttrDeltas[4] = delta;
            effSlot.PhaseA.AttrDeltas[5] = delta;
        }

        return true;
    }

    private bool ApplyPoisonDot(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        if ((targets.GetTimedFlags(target) & LevelMagicConstants.TimedFlagFreeAction) != 0
            || targets.GetClassByte(target) == LevelMagicConstants.ClassBarbarian)
        {
            return true;
        }

        var (ok, parms) = BuildTimedStatEffectParams(spell, slot, casterLevel);

        if (!ok || parms == null)
            return ok;

        var p = parms.Value;
        var resisted = vitals.ApplyElementalResistance(target, (short)p.Amount, spell.Element);
        var res = effects.ApplyEffect(
            target, LevelMagicConstants.StatusFlagPoisonDot, spell.Element, p.DurationA, p.PeriodB, p.LeftB);

        if (res.Status == MagicApplyEffectStatus.Applied && res.SlotIndex >= 0)
            session.Player.Attributes.ActiveEffects[res.SlotIndex].PhaseA.HpDelta = resisted;

        return true;
    }

    private bool ApplyParalyze(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var roll = RollSpellSuccess(spell, slot, casterLevel);

        if (roll == null)
            return false;

        if (!roll.Value.Succeeded)
            return true;

        var dur = LevelMagicRules.ComputeSpellDuration(spell, slot, casterLevel);

        if (dur == null)
            return false;

        if (targets.GetRaceOrType(target) == LevelMagicConstants.RaceHighElf
            || targets.GetClassByte(target) == LevelMagicConstants.ClassKnight)
        {
            return true;
        }

        effects.ApplyEffect(target, LevelMagicConstants.StatusFlagParalysis, 1, dur.Value, 1, ActiveEffectSlot.PhaseBFreeAtOnce);
        return true;
    }

    private bool ApplyDrainAttributes(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var (ok, parms) = BuildTimedStatEffectParams(spell, slot, casterLevel);

        if (!ok || parms == null)
            return ok;

        var p = parms.Value;
        var res = effects.ApplyEffect(
            target, LevelMagicConstants.StatusFlagCurseDrain, p.PeriodA, p.DurationA, p.PeriodB, p.LeftB);

        if (res.Status == MagicApplyEffectStatus.Applied && res.SlotIndex >= 0)
        {
            var delta = (sbyte)(byte)(p.Amount & 0xFF);
            var effSlot = session.Player.Attributes.ActiveEffects[res.SlotIndex];
            effSlot.PhaseA.AttrDeltas[1] = delta;
            effSlot.PhaseA.AttrDeltas[2] = delta;
            effSlot.PhaseA.AttrDeltas[6] = delta;
            effSlot.PhaseA.AttrDeltas[7] = delta;
        }

        return true;
    }

    private bool ApplyDeathFlag(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var roll = RollSpellSuccess(spell, slot, casterLevel);

        if (roll == null)
            return false;

        if (roll.Value.Succeeded)
            effects.ApplyEffect(target, LevelMagicConstants.StatusFlagDead, 0, 0, 0, 0);

        return true;
    }

    private (bool Ok, MagicEffectStartParams? Params) BuildTimedStatEffectParams(
        SpellDefinition spell, int slot, int casterLevel)
    {
        var roll = RollSpellSuccess(spell, slot, casterLevel);

        if (roll == null)
            return (false, null);

        if (!roll.Value.Succeeded)
            return (true, null);

        var durProduct = (uint)spell.Durations[slot] * (uint)casterLevel;
        return (true, new(
            (ushort)(0u - spell.PerLevelMin[slot]),
            spell.PerLevelMax[slot],
            (ushort)(durProduct & 0xFFFFu),
            (ushort)(durProduct >> 16),
            ActiveEffectSlot.PhaseBFreeAtOnce));
    }

    private void ShowSpellFailed() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionFailText, 15);

    private void ShowSpellSucceeded() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionSuccessText, 15);
}
