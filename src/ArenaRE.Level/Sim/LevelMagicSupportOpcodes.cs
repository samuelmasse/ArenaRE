namespace ArenaRE;

/// <summary>Executes defensive, utility, cure, world-charge, and timed-buff spell opcodes.</summary>
[Level]
public class LevelMagicSupportOpcodes(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelMagicState state,
    LevelMagicTargetAccess targets,
    LevelMagicEffectSlots effects,
    LevelMagicProjectileSpawner spawner)
{
    /// <summary>Opcode 2: Magic Shield, Create Wall, or Create Floor.</summary>
    public bool ApplyCreate(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel)
    {
        if (sub == 0)
        {
            var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

            if (scaled == null)
                return false;

            targets.SetMagicShield(target, (ushort)(scaled.Value + spell.BaseMin[slot]));

            if (target.IsPlayer)
                ShowSpellSucceeded();

            return true;
        }

        if (sub is not (1 or 2))
            return false;

        if (!target.IsPlayer)
            return true;

        if (grid.Meta.AreaKind == ArenaAreaKind.City)
        {
            ShowSpellFailed();
            return true;
        }

        if (sub == 1)
            state.World.WallSpellCount += spell.BaseMin[slot];
        else
            state.World.FloorSpellCount += spell.BaseMin[slot];

        return true;
    }

    /// <summary>Opcode 3: Cure Disease, Poison+Paralyze, Paralyze, or Curse/Drain.</summary>
    public bool ApplyCure(MagicSpellTarget target, byte sub, bool rollSucceeded)
    {
        if (sub > 3)
            return false;

        if (!rollSucceeded)
            return true;

        switch (sub)
        {
            case 0:
                effects.EndEffectFlag(target, LevelMagicConstants.StatusFlagDisease);
                break;

            case 1:
                effects.EndEffectFlag(target, LevelMagicConstants.StatusFlagPoisonDot);
                effects.EndEffectFlag(target, LevelMagicConstants.StatusFlagParalysis);
                break;

            case 2:
                effects.EndEffectFlag(target, LevelMagicConstants.StatusFlagParalysis);
                break;

            case 3:
                effects.EndEffectFlag(target, LevelMagicConstants.StatusFlagCurseDrain);
                break;
        }

        return true;
    }

    /// <summary>Opcode 6: Passwall or Create Pit.</summary>
    public void ApplyDestroy(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub)
    {
        if (!target.IsPlayer || sub > 1)
            return;

        if (grid.Meta.AreaKind == ArenaAreaKind.City)
        {
            ShowSpellFailed();
            return;
        }

        if (sub == 0)
            state.World.WallSpellCount -= spell.BaseMin[slot];
        else
            state.World.FloorSpellCount -= spell.BaseMin[slot];
    }

    /// <summary>Opcode 5: Invisibility or True Invisibility.</summary>
    public bool ApplyInvisibility(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

        if (scaled == null)
            return false;

        var chance = (ushort)(scaled.Value + spell.BaseMin[slot]);

        if ((short)LevelMagicRules.RollPercent(session.Rng) > (short)chance)
        {
            ShowSpellFailed();
            return true;
        }

        var duration = LevelMagicRules.ComputeSpellDuration(spell, slot, casterLevel);

        if (duration == null)
            return false;

        var strength = (state.Cast.CurrentSpellFlags & LevelMagicConstants.SpellFlagNormalInvis) != 0
            ? (ushort)0
            : (ushort)0xFFFF;
        targets.GetTimedDurations(target)[1] = duration.Value;
        targets.GetTimedStrengths(target)[1] = strength;
        ShowSpellSucceeded();
        session.Player.Status.TimedSpellFlags |= LevelMagicConstants.TimedFlagInvisibility;
        return true;
    }

    /// <summary>Opcode 9: Temporary attribute drain with Phase B restoration.</summary>
    public void ApplyAttributeBoth(MagicSpellTarget target, SpellDefinition spell, int slot, byte param, int casterLevel)
    {
        var duration = (ushort)(spell.Durations[slot] * casterLevel);
        var res = effects.ApplyEffect(
            target,
            LevelMagicConstants.StatusFlagTempEffect,
            duration,
            duration,
            spell.Divisors[slot],
            ActiveEffectSlot.PhaseBForever);

        if (res.Status != MagicApplyEffectStatus.Applied || res.SlotIndex < 0)
            return;

        var attrIdx = param & 0x0F;

        if (attrIdx < WorldPlayer.AttributeCount)
        {
            var effSlot = session.Player.Attributes.ActiveEffects[res.SlotIndex];
            effSlot.PhaseA.AttrDeltas[attrIdx] = (sbyte)(byte)(0 - spell.BaseMin[slot]);
            effSlot.PhaseB.AttrDeltas[attrIdx] = (sbyte)(byte)spell.BaseMax[slot];
        }

        ShowSpellSucceeded();
    }

    /// <summary>Opcode 10: Resist Element timed flag.</summary>
    public bool ApplyResistElement(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel)
    {
        var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

        if (scaled == null)
            return false;

        var divisor = spell.PerLevelMin[slot];

        if (divisor == 0)
            return false;

        var strength = (ushort)(scaled.Value + spell.BaseMin[slot]);
        var duration = (ushort)(((session.Player.Identity.Level + 1) / divisor) * spell.Durations[slot]);
        var bitIdx = 2 + (sub & 0x0F);
        var flagBit = (ushort)(4u << (sub & 0x1F));
        targets.SetTimedFlag(target, flagBit, bitIdx, duration, strength);
        return true;
    }

    /// <summary>Opcode 11: Fortify Attribute with Phase B decay.</summary>
    public void ApplyFortifyAttribute(MagicSpellTarget target, SpellDefinition spell, int slot, byte sub, int casterLevel)
    {
        if (effects.IsAttributeDrained(sub))
        {
            ShowDrained();
            return;
        }

        var duration = (ushort)(spell.Durations[slot] * casterLevel);
        var res = effects.ApplyEffect(
            target,
            LevelMagicConstants.StatusFlagDrainAttr,
            duration,
            duration,
            spell.Divisors[slot],
            ActiveEffectSlot.PhaseBForever);

        if (res.Status != MagicApplyEffectStatus.Applied || res.SlotIndex < 0)
        {
            ShowDrained();
            return;
        }

        var attrIdx = sub & 0x0F;

        if (attrIdx < WorldPlayer.AttributeCount)
        {
            var effSlot = session.Player.Attributes.ActiveEffects[res.SlotIndex];
            effSlot.PhaseA.AttrDeltas[attrIdx] = (sbyte)(byte)spell.BaseMin[slot];
            effSlot.PhaseB.AttrDeltas[attrIdx] = (sbyte)(byte)(0 - spell.BaseMax[slot]);
        }
    }

    /// <summary>Opcode 15: Sanctuary.</summary>
    public bool ApplySanctuary(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        var strength = ComputeTimedStrength(spell, slot, casterLevel);

        if (strength == null)
            return false;

        targets.SetTimedFlag(target, LevelMagicConstants.TimedFlagSanctuary, 0, strength.Value, null);
        return true;
    }

    /// <summary>Opcode 16: Levitate / Water Walking.</summary>
    public bool ApplyLevitate(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        if (motor.Position.Z <= 0 && grid.GetWall(motor.TileX, motor.TileY) != 0)
        {
            ShowSpellFailed();
            return true;
        }

        var strength = ComputeTimedStrength(spell, slot, casterLevel);

        if (strength == null)
            return false;

        targets.SetTimedFlag(target, LevelMagicConstants.TimedFlagLevitate, 7, strength.Value, null);

        if (target.IsPlayer && motor.IsInBoat)
            motor.IsInBoat = false;

        return true;
    }

    /// <summary>Opcode 17: Personal Light buff or projected Light Ball missile.</summary>
    public bool ApplyLightSpellEffect(MagicSpellTarget target, SpellDefinition spell, int slot, int casterLevel)
    {
        if ((spell.Flags & LevelMagicConstants.SpellFlagLightMissile) != 0)
            return spawner.LaunchLightMissile(spell.BaseMin[slot]) != null;

        var duration = (ushort)(spell.Durations[slot] * casterLevel);
        targets.SetTimedFlag(target, LevelMagicConstants.TimedFlagLight, 8, duration, spell.BaseMin[slot]);
        return true;
    }

    /// <summary>Opcodes 22-24: Spell Absorption, Spell Reflection, and Resist Spells.</summary>
    public bool ApplyTimedPair(
        MagicSpellTarget target, SpellDefinition spell, int slot, ushort flagBit, int bitIndex, bool addBase, int casterLevel)
    {
        var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

        if (scaled == null)
            return false;

        var strength = addBase ? (ushort)(scaled.Value + spell.BaseMin[slot]) : scaled.Value;
        var duration = LevelMagicRules.ComputeSpellDuration(spell, slot, casterLevel);

        if (duration == null)
            return false;

        targets.SetTimedFlag(target, flagBit, bitIndex, duration.Value, strength);
        session.Player.Hud.HudPortraitDirty = true;
        return true;
    }

    private ushort? ComputeTimedStrength(SpellDefinition spell, int slot, int casterLevel)
    {
        var scaled = LevelMagicRules.ComputeScaledPerLevel(spell, slot, casterLevel);

        if (scaled == null)
            return null;

        session.Player.Hud.HudPortraitDirty = true;
        return (ushort)(scaled.Value + spell.BaseMin[slot]);
    }

    private void ShowSpellFailed() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionFailText, 15);

    private void ShowSpellSucceeded() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionSuccessText, 15);

    private void ShowDrained() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages.AttrDrained, 15);
}
