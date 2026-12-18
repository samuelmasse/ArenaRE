namespace ArenaRE;

/// <summary>Executes instant damage, instant death, transfer, HP drain over time, and silence spell opcodes.</summary>
[Level]
public class LevelMagicOffenseOpcodes(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelMagicState state,
    LevelMagicTargetAccess targets,
    LevelMagicResistAndVitals vitals,
    LevelMagicEffectSlots effects)
{
    /// <summary>Opcode 4: Instant HP, Fatigue, or SP damage.</summary>
    public bool ApplyInstantDamage(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel)
    {
        var amount = LevelMagicRules.RollNegatedAmount(session.Rng, spell, slot, casterLevel);

        if (amount == null)
            return false;

        if (sub == 0)
        {
            vitals.ApplyHpChange(target, (short)amount.Value, spell.Element);
            return true;
        }

        if (sub == 1)
        {
            targets.SetFatigue(target, (ushort)(targets.GetFatigue(target) + amount.Value));
            return true;
        }

        if (sub == 2)
        {
            var nextSp = (short)(targets.GetSp(target) + (short)amount.Value);
            targets.SetSp(target, nextSp < 0 ? 0 : nextSp);
            return true;
        }

        return false;
    }

    /// <summary>Opcode 7: Instant Death / Disintegrate.</summary>
    public bool ApplyInstantDeath(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

        if (scaled == null)
            return false;

        var chance = (ushort)(scaled.Value + spell.BaseMin[slot]);
        var roll = LevelMagicRules.RollPercent(session.Rng);

        if (chance > roll)
        {
            ShowSpellFailed();
            return true;
        }

        targets.SetHp(target, -1);
        vitals.CheckRecordVitals(target);
        ShowSpellSucceeded();
        return true;
    }

    /// <summary>Opcode 13: Transfers attribute, HP, SP, or Fatigue from <paramref name="target"/> to the player.</summary>
    public bool ApplyTransferOpcode(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, ushort param)
    {
        if (sub > 1)
            return false;

        var transferParam = sub == 1 ? (ushort)(param * 2 + 8) : param;
        var failed = ExecuteTransfer(target, spell, slot, transferParam);

        if (failed)
            ShowSpellFailed();
        else
            ShowSpellSucceeded();

        session.Player.Hud.HudPortraitDirty = true;
        return true;
    }

    /// <summary>Opcode 20: HP drain / regenerate over time with max-HP tracking.</summary>
    public void ApplyHpDrainOverTime(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var duration = (ushort)(spell.Divisors[slot] * casterLevel);
        var amount = spell.BaseMin[slot];
        var period = spell.BaseMax[slot];
        var res = effects.ApplyEffect(
            target, LevelMagicConstants.StatusFlagDrainsMax, period, duration, 1, ActiveEffectSlot.PhaseBFreeAtOnce);

        if (res.Status == MagicApplyEffectStatus.Applied && res.SlotIndex >= 0)
            session.Player.Attributes.ActiveEffects[res.SlotIndex].PhaseA.HpDelta = (short)amount;
    }

    /// <summary>Opcode 21: Silence.</summary>
    public bool ApplySilence(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

        if (scaled == null)
            return false;

        var levelDiff = (byte)(casterLevel - targets.GetLevel(target));
        var chance = (ushort)(scaled.Value + (ushort)(levelDiff * 5));
        var roll = LevelMagicRules.RollPercent(session.Rng);

        if ((short)roll > (short)chance)
        {
            if (target.IsPlayer)
                ShowSpellFailed();

            return true;
        }

        var duration = LevelMagicRules.ComputeSpellDuration(spell, slot, casterLevel);

        if (duration == null)
            return false;

        targets.SetTimedFlag(target, LevelMagicConstants.TimedFlagSilence, 9, duration.Value, null);

        if (target.IsPlayer)
            ShowSpellSucceeded();

        return true;
    }

    private bool ExecuteTransfer(MagicSpellTarget target, SpellDefinition spell, int slot, ushort param)
    {
        var amount = (ushort)(0 - spell.BaseMin[slot]);
        var negAmount = (ushort)(0u - amount);
        var sel = param & 0x0F;

        if (sel < WorldPlayer.AttributeCount)
        {
            TransferAttributePair(target, sel, amount, negAmount);
            return false;
        }

        if (sel == 8)
        {
            vitals.ApplyHpChange(target, (short)amount, 4);
            var nextHp = (short)(session.Player.Vitals.Hp + (short)negAmount);
            session.Player.Vitals.Hp = Math.Min(session.Player.Vitals.MaxHp, nextHp);
            session.Player.Hud.HudPortraitDirty = true;
            return false;
        }

        if (sel == 0x0C)
        {
            if ((targets.GetStatusFlags(target) & LevelMagicConstants.StatusFlagCreature) != 0 || targets.GetSp(target) == 0)
                return true;

            var tSp = (short)(targets.GetSp(target) + (short)amount);
            targets.SetSp(target, tSp < 0 ? 0 : tSp);
            var pSp = (short)(session.Player.Vitals.Sp + (short)negAmount);
            session.Player.Vitals.Sp = pSp < 0 ? 0 : Math.Min(session.Player.Vitals.MaxSp, pSp);
            return false;
        }

        TransferFatiguePair(target, amount, negAmount);
        return false;
    }

    private void TransferAttributePair(MagicSpellTarget target, int attrIdx, ushort amount, ushort negAmount)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            var rec = pass == 0 ? target : MagicSpellTarget.Player;
            var delta = pass == 0 ? amount : negAmount;
            state.RestoringPhaseB = true;
            var next = LevelMagicEffectMath.AdjustAttributeToward(
                targets.GetAttr(rec, attrIdx),
                targets.GetBaseAttr(rec, attrIdx),
                (sbyte)(byte)(delta & 0xFF),
                true,
                ref state.Cast.AppliedFieldCount);
            state.RestoringPhaseB = false;
            targets.SetAttr(rec, attrIdx, next);
            targets.RecomputeDerived(rec);
        }
    }

    private void TransferFatiguePair(MagicSpellTarget target, ushort amount, ushort negAmount)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            var rec = pass == 0 ? target : MagicSpellTarget.Player;
            var fatDelta = (short)(ushort)((pass == 0 ? amount : negAmount) << 6);
            var nextFat = (short)(targets.GetFatigue(rec) + fatDelta);
            var cap = (targets.GetAttr(rec, 0) + targets.GetAttr(rec, 5)) << 6;
            targets.SetFatigue(rec, fatDelta < 0 && nextFat < 0 ? 0 : nextFat > cap ? cap : nextFat);
        }
    }

    private void ShowSpellFailed() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionFailText, 35);

    private void ShowSpellSucceeded() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionSuccessText, 15);
}
