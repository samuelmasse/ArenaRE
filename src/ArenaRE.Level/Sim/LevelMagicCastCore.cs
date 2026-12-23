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
        var launchOrigin = touchTarget is { IsPlayer: false }
            ? motor.CameraPosition
            : motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics)
                ? motor.Pose.PreVerticalPhysicsPosition
                : motor.Position;
        spawner.LaunchSpellProjectile(castSlot, false, launchOrigin, aimHeading, 0);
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
    public bool TryActorCastSpell(EntMutIdx caster, int spellId) => TryActorCastSpell(caster, spellId, out _);

    /// <summary>Casts <paramref name="spellId"/> from an actor, reporting whether it resolved as a self-targeted spell.</summary>
    public bool TryActorCastSpell(EntMutIdx caster, int spellId, out bool isSelfCast)
    {
        isSelfCast = false;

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
        isSelfCast = true;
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

        if (!resolved.Value.IsPlayer)
            resolver.SpawnTouchActorFlash(resolved.Value.Actor);

        state.Targets.Active.Clear();
        state.Targets.Active.Add(resolved.Value);
        resolver.CastApply(castSlot);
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
        sounds.EnqueueAtPlayer("EXPLODE.VOC", motor.Position, 0.92f, LevelSoundQueue.AutoPriority, 8);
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
        var msgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages;
        var targetType = (sbyte)spell.TargetType;
        string promptText;
        MagicCastTargetKind targetKind;

        if ((spell.Flags & LevelMagicConstants.SpellFlagLightMissile) != 0)
        {
            promptText = msgs.PromptAim;
            targetKind = MagicCastTargetKind.Aimed;
        }
        else if (targetType <= 0)
            return false;
        else if (targetType == 1)
        {
            promptText = msgs.PromptTouch;
            targetKind = MagicCastTargetKind.Touch;
        }
        else if (targetType is 2 or 4)
        {
            promptText = msgs.PromptAim;
            targetKind = MagicCastTargetKind.Aimed;
        }
        else
        {
            promptText = msgs.PromptArea;
            targetKind = MagicCastTargetKind.Area;
        }

        state.Cast.PendingCastSlot = castSlot;
        state.Cast.PendingTargetKind = targetKind;
        state.CastRecords[castSlot].Flags |= LevelMagicConstants.CastFlagAimed;
        ShowPromptMessage(promptText);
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
