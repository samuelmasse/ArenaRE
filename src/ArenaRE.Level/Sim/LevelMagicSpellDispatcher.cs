namespace ArenaRE;

/// <summary>Dispatches all 25 Arena spell opcodes and iterates cast targets with Spell Reflection support.</summary>
[Level]
public class LevelMagicSpellDispatcher(
    LevelMagicState state,
    LevelMagicTimedFlags timedFlags,
    LevelMagicAfflictionOpcodes afflictions,
    LevelMagicOffenseOpcodes offense,
    LevelMagicSupportOpcodes support,
    LevelMagicRestoreOpcodes restore,
    LevelMagicWorldSpells worldSpells)
{
    /// <summary>Applies cast record <paramref name="castSlot"/> across all active targets, honoring Spell Reflection.</summary>
    public bool CastApply(int castSlot)
    {
        if ((uint)castSlot >= LevelMagicConstants.CastRecordCount)
            return false;

        ref var castRec = ref state.CastRecords[castSlot];
        castRec.Flags = (ushort)(castRec.Flags & ~LevelMagicConstants.CastFlagInUse);
        var active = state.Targets.Active;

        if (active.Count == 0)
            return true;

        state.Cast.ActiveCastSlot = castSlot;
        var spell = castRec.Spell;
        var caster = castRec.Caster;
        var casterLevel = castRec.CasterLevel;
        var targetType = (sbyte)spell.TargetType;
        state.Cast.CurrentSpellFlags = spell.Flags;
        var reflected = state.Targets.Reflected;
        reflected.Clear();

        var index = 0;
        var processed = 0;

        while (index < active.Count && processed < LevelMagicConstants.MaxReflectedIterations)
        {
            var target = active[index++];
            processed++;
            ProcessCastTarget(target, caster, spell, casterLevel, targetType);
            DrainReflectedTargets(active, reflected);
        }

        return true;
    }

    private void ProcessCastTarget(
        MagicSpellTarget target,
        MagicSpellTarget caster,
        SpellDefinition spell,
        int casterLevel,
        sbyte targetType)
    {
        if (!target.IsPlayer && (!target.Actor.IsAlive || (target.Actor.Flags & LevelEntFlags.Dead) != 0))
            return;

        var checkStopped = true;

        if (LevelMagicRules.TargetsEqual(target, caster))
        {
            if (targetType == 3)
                return;

            if (targetType <= 0)
                checkStopped = false;
        }

        if (!checkStopped || !timedFlags.CheckSpellStopped(target, spell.Cost))
            ApplySpellEffects(target, spell, casterLevel);
    }

    private static void DrainReflectedTargets(List<MagicSpellTarget> active, List<MagicSpellTarget> reflected)
    {
        if (reflected.Count == 0)
            return;

        for (var r = 0; r < reflected.Count; r++)
            active.Add(reflected[r]);

        reflected.Clear();
    }

    /// <summary>Executes all 3 active effect slots of <paramref name="spell"/> on <paramref name="target"/>.</summary>
    public bool ApplySpellEffects(MagicSpellTarget target, SpellDefinition spell, int casterLevel)
    {
        state.Cast.CurrentCasterLevel = casterLevel;

        for (var slot = 0; slot < SpellListDat.EffectSlots; slot++)
        {
            var kind = spell.EffectKinds[slot];

            if (kind >= 25)
                continue;

            if (!ApplySingleSlot(target, spell, slot, kind, casterLevel))
                return false;
        }

        return true;
    }

    private bool ApplySingleSlot(MagicSpellTarget target, SpellDefinition spell, int slot, byte kind, int casterLevel)
    {
        var sub = spell.EffectSubKinds[slot];
        var param = spell.EffectParams[slot];

        return kind switch
        {
            0 => afflictions.ApplyAffliction(target, spell, slot, sub, casterLevel),
            1 => afflictions.ApplyContinuousDrain(target, spell, slot, sub, casterLevel),
            2 => support.ApplyCreate(target, spell, slot, sub, casterLevel),
            3 => ApplyCureOpcode(target, spell, slot, sub, casterLevel),
            4 => offense.ApplyInstantDamage(target, spell, slot, sub, casterLevel),
            5 => support.ApplyInvisibility(target, spell, slot, casterLevel),
            6 => ApplyDestroyOpcode(target, spell, slot, sub),
            7 => offense.ApplyInstantDeath(target, spell, slot, casterLevel),
            9 => ApplyAttributeBothOpcode(target, spell, slot, param, casterLevel),
            10 => support.ApplyResistElement(target, spell, slot, sub, casterLevel),
            11 => ApplyFortifyOpcode(target, spell, slot, sub, casterLevel),
            12 => restore.ApplyRestore(target, spell, slot, sub, param, casterLevel),
            13 => offense.ApplyTransferOpcode(target, spell, slot, sub, param),
            15 => support.ApplySanctuary(target, spell, slot, casterLevel),
            16 => support.ApplyLevitate(target, spell, slot, casterLevel),
            17 => support.ApplyLightSpellEffect(target, spell, slot, casterLevel),
            18 => ApplyWizardLockOpcode(casterLevel),
            19 => ApplyOpenLockOpcode(spell, slot, casterLevel),
            20 => ApplyHpDrainOpcode(target, spell, slot, casterLevel),
            21 => offense.ApplySilence(target, spell, slot, casterLevel),
            22 => support.ApplyTimedPair(target, spell, slot, LevelMagicConstants.TimedFlagAbsorb, 10, false, casterLevel),
            23 => support.ApplyTimedPair(target, spell, slot, LevelMagicConstants.TimedFlagReflect, 11, true, casterLevel),
            24 => support.ApplyTimedPair(target, spell, slot, LevelMagicConstants.TimedFlagResistSpells, 12, true, casterLevel),
            _ => true,
        };
    }

    private bool ApplyCureOpcode(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel)
    {
        if (sub > 3)
            return false;

        var roll = afflictions.RollSpellSuccess(spell, slot, casterLevel);
        return roll != null && support.ApplyCure(target, sub, roll.Value.Succeeded);
    }

    private bool ApplyDestroyOpcode(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub)
    {
        support.ApplyDestroy(target, spell, slot, sub);
        return true;
    }

    private bool ApplyAttributeBothOpcode(MagicSpellTarget target, SpellDefinition spell, int slot, byte param, int casterLevel)
    {
        support.ApplyAttributeBoth(target, spell, slot, param, casterLevel);
        return true;
    }

    private bool ApplyFortifyOpcode(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel)
    {
        support.ApplyFortifyAttribute(target, spell, slot, sub, casterLevel);
        return true;
    }

    private bool ApplyWizardLockOpcode(int casterLevel)
    {
        state.World.LockSpellLevel = casterLevel;
        return true;
    }

    private bool ApplyOpenLockOpcode(SpellDefinition spell, int slot, int casterLevel)
    {
        state.World.OpenSpellCasterLevel = casterLevel;
        var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

        if (scaled == null)
            return false;

        worldSpells.SetOpenSpellPower((ushort)(scaled.Value + spell.BaseMin[slot]));
        return true;
    }

    private bool ApplyHpDrainOpcode(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        offense.ApplyHpDrainOverTime(target, spell, slot, casterLevel);
        return true;
    }
}
