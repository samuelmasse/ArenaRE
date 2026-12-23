namespace ArenaRE;

/// <summary>Executes Fatigue, HP, SP, and Attribute restoration spell opcodes.</summary>
[Level]
public class LevelMagicRestoreOpcodes(
    WorldSession session,
    LevelMagicState state,
    LevelMagicTargetAccess targets)
{
    /// <summary>Opcode 12: Restore Fatigue, Heal HP, Restore SP, or Restore Attribute.</summary>
    public bool ApplyRestore(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, byte param, int casterLevel)
    {
        var baseRoll = LevelMagicRules.RollBaseAmount(session.Rng, spell, slot);
        var scaledRoll = LevelMagicRules.RollScaledAmount(session.Rng, spell, slot, casterLevel);

        if (scaledRoll == null)
            return false;

        var total = (ushort)(scaledRoll.Value.Amount + baseRoll);
        return sub switch
        {
            0 => RestoreFatigue(target, total),
            1 => RestoreHp(target, total),
            2 => RestoreSp(target, total),
            3 => RestoreAttribute(target, param, total),
            _ => false,
        };
    }

    private bool RestoreFatigue(MagicSpellTarget target, ushort total)
    {
        var quotient = ((uint)(int)(short)total << 8) / 100u;

        if (quotient >= 0x10000u)
            return false;

        var cap = (targets.GetAttr(target, 0) + targets.GetAttr(target, 5)) << 6;
        var next = (ushort)(((ushort)quotient << 6) + targets.GetFatigue(target));
        targets.SetFatigue(target, next > cap ? cap : next);

        if (target.IsPlayer)
            session.Player.Hud.HudPortraitDirty = true;

        return true;
    }

    private bool RestoreHp(MagicSpellTarget target, ushort total)
    {
        var maxHp = targets.GetMaxHp(target);
        var nextHp = (ushort)(targets.GetHp(target) + total);
        targets.SetHp(target, nextHp > maxHp ? maxHp : nextHp);

        if (target.IsPlayer)
            session.Player.Hud.HudPortraitDirty = true;

        return true;
    }

    private bool RestoreSp(MagicSpellTarget target, ushort total)
    {
        var maxSp = targets.GetMaxSp(target);
        var nextSp = (ushort)(targets.GetSp(target) + total);
        targets.SetSp(target, nextSp > maxSp ? maxSp : nextSp);

        if (target.IsPlayer)
            session.Player.Hud.HudPortraitDirty = true;

        return true;
    }

    private bool RestoreAttribute(MagicSpellTarget target, byte param, ushort total)
    {
        var attrIdx = param & 0x0F;

        if (attrIdx >= WorldPlayer.AttributeCount)
            return true;

        state.RestoringPhaseB = true;
        var next = LevelMagicEffectMath.AdjustAttributeToward(
            targets.GetAttr(target, attrIdx),
            targets.GetBaseAttr(target, attrIdx),
            (sbyte)(byte)(total & 0xFF),
            true,
            ref state.Cast.AppliedFieldCount);
        state.RestoringPhaseB = false;
        targets.SetAttr(target, attrIdx, next);
        targets.RecomputeDerived(target);

        if (target.IsPlayer)
            session.Player.Hud.HudPortraitDirty = true;

        return true;
    }
}
