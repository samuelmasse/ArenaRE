namespace ArenaRE;

/// <summary>Manages cast record setup, targeting prompts, cast resolution, and hostile actor spellcasting.</summary>
[Level]
public class LevelMagicCastCore(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelMagicState state,
    LevelMagicTargetAccess targets,
    LevelMagicProjectileSpawner spawner,
    LevelMagicTargetResolver resolver)
{
    /// <summary>Initializes a cast record for <paramref name="caster"/> casting <paramref name="spellId"/>.</summary>
    public (int CastSlot, bool SelfCast) PlayerCastSpell(MagicSpellTarget caster, int spellId)
    {
        var spellOpt = session.State.Archive.TryGetSpell(spellId);

        if (spellOpt == null)
            return (-1, false);

        var castSlot = state.AllocateCastRecord();

        if (castSlot < 0)
            return (-1, false);

        var spell = spellOpt.Value;
        var casterLevel = targets.GetLevel(caster) + 1;
        state.Cast.CurrentCasterLevel = casterLevel;
        ref var rec = ref state.CastRecords[castSlot];
        rec.Spell = spell;
        rec.SpellId = spellId;
        rec.Caster = caster;
        rec.CasterLevel = casterLevel;
        rec.AuxActor = default;
        rec.HasAuxActor = false;

        if (SetupCastPrompt(castSlot, spell))
        {
            state.SavedWeaponDrawn = motor.IsWeaponDrawn;
            motor.IsWeaponDrawn = false;
            state.HandsLowered = true;
            return (castSlot, false);
        }

        state.Cast.PendingCastSlot = -1;
        CastOnPlayer(castSlot);
        return (castSlot, true);
    }

    /// <summary>Restores player weapon state, clears pending cast, and arms the post-cast cooldown.</summary>
    public void FinishCast()
    {
        if (state.SavedWeaponDrawn)
            motor.IsWeaponDrawn = true;

        state.SavedWeaponDrawn = false;
        state.HandsLowered = false;
        state.Cast.PendingCastSlot = -1;
        state.World.CastCooldownTicks = LevelMagicConstants.DefaultCastCooldown;
        motor.Messages.ClearHudMessage();
    }

    /// <summary>Resolves the currently pending cast for a touch target, area detonation, projected light, or aimed bolt.</summary>
    public bool ResolvePendingCast(MagicSpellTarget? touchTarget, int cursorX, int viewCenterX)
    {
        if (state.Cast.PendingCastSlot < 0)
            return false;

        var castSlot = state.Cast.PendingCastSlot;
        var spell = state.CastRecords[castSlot].Spell;
        var targetType = (byte)(spell.TargetType & 0xFF);

        if (targetType == 1)
            return ResolvePendingTouch(castSlot, touchTarget);

        if (targetType == 3)
            return ResolvePendingArea(castSlot, spell);

        if ((spell.Flags & LevelMagicConstants.SpellFlagLightMissile) != 0)
        {
            CastOnPlayer(castSlot);
            FinishCast();
            return true;
        }

        var aimHeading = AimCastFromPlayer(cursorX, viewCenterX);
        spawner.LaunchSpellProjectile(castSlot, false, motor.Position, aimHeading, 0);
        FinishCast();
        return true;
    }

    /// <summary>Immediately resolves any pending cast aimed straight ahead of the player.</summary>
    public void ResolvePendingCastAutoAhead()
    {
        if (state.Cast.PendingCastSlot < 0)
            return;

        if (state.Cast.PendingTargetKind == MagicCastTargetKind.Touch)
            ResolvePendingCast(resolver.FindActorAheadForTouch(), 160, 160);
        else
            ResolvePendingCast(null, 160, 160);
    }

    /// <summary>Casts <paramref name="spellId"/> from a creature or humanoid actor (aimed projectile or self-buff).</summary>
    public bool TryActorCastSpell(EntMutIdx caster, int spellId)
    {
        if (!caster.IsAlive || (caster.Flags & LevelEntFlags.Dead) != 0)
            return false;

        var casterTarget = MagicSpellTarget.ForActor(caster);

        if ((targets.GetTimedFlags(casterTarget) & LevelMagicConstants.TimedFlagSilence) != 0
            || (caster.Flags & LevelEntFlags.Silenced) != 0)
        {
            return true;
        }

        var spellOpt = session.State.Archive.TryGetSpell(spellId);

        if (spellOpt == null)
            return false;

        var castSlot = state.AllocateCastRecord();

        if (castSlot < 0)
            return false;

        var spell = spellOpt.Value;
        var level = targets.GetLevel(casterTarget) + 1;
        state.Cast.CurrentCasterLevel = level;
        ref var rec = ref state.CastRecords[castSlot];
        rec.Spell = spell;
        rec.SpellId = spellId;
        rec.Caster = casterTarget;
        rec.CasterLevel = level;

        if ((sbyte)spell.TargetType > 0)
        {
            rec.Flags |= LevelMagicConstants.CastFlagAimed;
            var camPos = motor.CameraPosition;
            var heading = LevelMagicRules.ComputeTravelHeading(caster.Position.X, caster.Position.Y, camPos.X, camPos.Y);
            spawner.LaunchSpellProjectile(castSlot, true, caster.Position, heading, 0);
            return true;
        }

        state.Targets.Active.Clear();
        state.Targets.Active.Add(casterTarget);
        resolver.CastApply(castSlot);
        return true;
    }

    private bool ResolvePendingTouch(int castSlot, MagicSpellTarget? touchTarget)
    {
        var resolved = touchTarget ?? resolver.FindActorAheadForTouch();

        if (resolved == null)
        {
            FinishCast();
            return true;
        }

        state.Targets.Active.Clear();
        state.Targets.Active.Add(resolved.Value);
        resolver.CastApply(castSlot);
        sounds.Enqueue("BURST5.VOC", 0.88f);
        FinishCast();
        return true;
    }

    private bool ResolvePendingArea(int castSlot, SpellDefinition spell)
    {
        var rec = state.CastRecords[castSlot];

        if (rec.HasAuxActor && rec.AuxActor.IsAlive)
        {
            var pos = rec.AuxActor.Position;
            resolver.ApplySpellImpact(castSlot, pos.X, pos.Y, false, null, null);
            FinishCast();
            return true;
        }

        spawner.LoadCastHandsAndSelectFlat(spell, false, 0);
        sounds.EnqueueSpatial("EXPLODE.VOC", motor.Position, 0.92f, LevelSoundQueue.AutoPriority, 8, 0);
        resolver.ApplySpellImpact(castSlot, motor.Position.X, motor.Position.Y, false, null, null);
        FinishCast();
        return true;
    }

    private void CastOnPlayer(int castSlot)
    {
        state.Targets.Active.Clear();
        state.Targets.Active.Add(MagicSpellTarget.Player);
        resolver.CastApply(castSlot);
    }

    private bool SetupCastPrompt(int castSlot, SpellDefinition spell)
    {
        var targetType = (byte)(spell.TargetType & 0xFF);

        if (targetType == 0)
            return false;

        var msgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages;
        state.Cast.PendingCastSlot = castSlot;

        if (targetType == 1)
        {
            state.Cast.PendingTargetKind = MagicCastTargetKind.Touch;
            ShowPromptMessage(msgs.PromptTouch);
            return true;
        }

        if (targetType == 3)
        {
            state.Cast.PendingTargetKind = MagicCastTargetKind.Area;
            ShowPromptMessage(msgs.PromptArea);
            return true;
        }

        state.Cast.PendingTargetKind = MagicCastTargetKind.Aimed;
        state.CastRecords[castSlot].Flags |= LevelMagicConstants.CastFlagAimed;
        ShowPromptMessage(msgs.PromptAim);
        return true;
    }

    private int AimCastFromPlayer(int cursorX, int viewCenterX)
    {
        var halfDelta = (short)(cursorX - viewCenterX) >> 1;
        return (motor.Heading + halfDelta) & 0x01FF;
    }

    private void ShowPromptMessage(string msg)
    {
        if (msg.Length > 0)
            motor.ShowMessage(msg, 60);
    }
}
