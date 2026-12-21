namespace ArenaRE;

/// <summary>Steps live and dead monster/humanoid AI, chasing, melee/ranged attacks, regeneration, and sprite frames.</summary>
[Level]
public class LevelAiActorStepper(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelAiState state,
    LevelAiSlotPool pool,
    LevelAiNavigation nav,
    LevelAiActorCombat actorCombat)
{
    /// <summary>Returns the ambient sound filename for a monster creature type, or empty if none.</summary>
    public string ResolveMonsterSoundName(int creatureTypeId) =>
        ArenaCreatureCatalog.IsMonsterCreatureType(creatureTypeId)
            ? ArenaCreatureRules.GetCreatureSoundFilename(content.Catalog.Tables, creatureTypeId)
            : string.Empty;

    /// <summary>Steps a dead actor's corpse despawn, resurrection timer, and death frame sequence.</summary>
    public void StepDeadActor(EntMutIdx ent, int elapsedMinutes)
    {
        pool.EnsureActorComponents(ent);

        if (LevelAiRules.ApproxDist(ent.Position, motor.CameraPosition) >= LevelAiRules.CreatureActiveRadius
            && (ent.Flags & LevelEntFlags.Resurrectable) == 0)
        {
            pool.ReleaseActiveSlot(ent);
            pool.ClearActorActiveEffects(ent);
            pool.DisposeSteppedActor(ent);
            return;
        }

        if (ent.MaxHp <= 0)
            ent.Flags &= ~LevelEntFlags.Resurrectable;

        if ((ent.Flags & LevelEntFlags.Resurrectable) != 0 && ent.MaxHp > 0)
            LevelAiFrameRules.StepDeadResurrection(ent, elapsedMinutes);

        if ((ent.Flags & LevelEntFlags.Humanoid) != 0)
        {
            ent.AnimFrame = 255;
            ent.ActorFlags &= ~ActorBehaviorFlags.IsAttacking;
            ent.Flags &= ~LevelEntFlags.Invisible;
        }
        else
        {
            LevelAiFrameRules.StepDyingMonsterFrame(ent, content.Catalog.Tables, out var vanish, out var playSound);

            if (vanish)
            {
                pool.ReleaseActiveSlot(ent);
                pool.DisposeSteppedActor(ent);
                return;
            }

            if (playSound)
                actorCombat.PlayCreatureDeathSound(ent.Position);
        }

        LevelAiRules.SyncActorRenderFlags(ent);
    }

    /// <summary>Steps a living monster or humanoid enemy's wake check, regeneration, thinking, range release, and animation.</summary>
    public void StepCreature(EntMutIdx ent, int elapsedMinutes)
    {
        pool.EnsureActorComponents(ent);
        var dist = LevelAiRules.ApproxDist(ent.Position, motor.CameraPosition);

        if ((ent.ActorFlags & ActorBehaviorFlags.IsActiveSlot) == 0 && (ent.Flags & LevelEntFlags.Alerted) == 0)
        {
            if (dist >= LevelAiRules.CreatureActiveRadius
                || state.Counters.ActiveCreatureCount >= LevelAiRules.MaxActiveCreatures)
            {
                return;
            }

            ent.ActorFlags |= ActorBehaviorFlags.IsActiveSlot;
            ent.Flags |= LevelEntFlags.Alerted;
            state.Counters.ActiveCreatureCount++;
        }

        if (elapsedMinutes > 0 && (ent.Flags & LevelEntFlags.Humanoid) == 0 && ent.MaxHp > 0)
            LevelAiFrameRules.StepLivingMonsterRegen(ent, elapsedMinutes);

        if ((ent.Flags & LevelEntFlags.Surrendered) != 0 || (ent.Flags & LevelEntFlags.Hostile) == 0)
        {
            ent.Heading = LevelCombatMath.ComputeHeading(
                ent.Position.X, ent.Position.Y, motor.CameraPosition.X, motor.CameraPosition.Y);
            ent.AnimFrame = 0;
            return;
        }

        var isMonster = (ent.Flags & LevelEntFlags.Humanoid) == 0;

        if ((ent.Flags & LevelEntFlags.Paralyzed) != 0)
            ent.AnimFrame = 0;
        else
            ThinkActiveCreature(ent, dist, isMonster);

        if (LevelAiRules.ApproxDist(ent.Position, motor.CameraPosition) >= LevelAiRules.CreatureActiveRadius)
        {
            pool.ReleaseFarCreature(ent);
            return;
        }

        if ((ent.Flags & LevelEntFlags.Paralyzed) == 0)
            UpdatePostThinkFrame(ent, isMonster);

        LevelAiRules.SyncActorRenderFlags(ent);
    }

    /// <summary>Returns whether <paramref name="ent"/> ignores an invisible player.</summary>
    public bool IsActorPeaceful(EntMutIdx ent)
    {
        if ((session.Player.Status.TimedSpellFlags & LevelAiRules.PlayerTimedFlagInvisible) == 0
            || state.Counters.CalmTimerTicks != 0)
        {
            return false;
        }

        if ((ent.Flags & LevelEntFlags.SeeInvisible) != 0)
            return false;

        if ((ent.Flags & LevelEntFlags.Humanoid) != 0)
            return true;

        return !ArenaCreatureRules.CanCreatureSeeInvisible(ent.CreatureTypeId);
    }

    private void ThinkActiveCreature(EntMutIdx ent, int dist, bool isMonster)
    {
        if (ent.AttackCooldown > 0)
            ent.AttackCooldown--;

        var beh = ent.ActorBehavior;

        if (beh.RangedCooldown > 0)
        {
            beh.RangedCooldown--;
            ent.ActorBehavior = beh;
        }

        var speed = ((LevelAiFrameRules.ResolveSpeedAttribute(ent, content.Catalog.Tables) * 20) >> 8) + 20;

        if (isMonster && ent.AnimFrame >= 8)
        {
            if (ent.AnimFrame == 10)
                actorCombat.DeliverActorBlow(ent);

            return;
        }

        var jitter = (short)session.Rng.Next() >> 13;
        var heading = (ent.Heading + jitter) & LevelAiRules.HeadingMask;
        var wandering = true;

        if (!IsActorPeaceful(ent) && (session.Player.Status.TimedSpellFlags & LevelAiRules.PlayerTimedFlagSanctuary) == 0)
        {
            heading = LevelCombatMath.ComputeHeading(
                ent.Position.X, ent.Position.Y, motor.CameraPosition.X, motor.CameraPosition.Y);
            wandering = false;
        }
        else ent.AnimFrame = 0;

        if (isMonster)
            ent.ActorFlags &= ~ActorBehaviorFlags.IsAttacking;

        ent.Heading = heading;

        if (wandering)
            ChaseAndCast(ent, speed, true, isMonster);
        else TryMeleeOrChase(ent, dist, speed, isMonster);
    }

    private void TryMeleeOrChase(EntMutIdx ent, int dist, int speed, bool isMonster)
    {
        var inMeleeRange = dist <= LevelAiRules.MeleeAttackRange;

        if (inMeleeRange && motor.CameraPosition.Z < 0)
        {
            var renderedTile = motor.Pose.RenderedPlayerTile;

            if ((short)grid.GetWall(renderedTile.X, renderedTile.Y) > 0)
                inMeleeRange = false;
        }

        if (!inMeleeRange)
        {
            ChaseAndCast(ent, speed, false, isMonster);
            return;
        }

        state.IsHostileClose = true;

        if (isMonster)
        {
            ent.ActorFlags = (ent.ActorFlags | ActorBehaviorFlags.IsAttacking) & ~ActorBehaviorFlags.IsBusy;

            if (ent.AnimFrame >= 6)
                return;
        }
        else if ((ent.ActorFlags & ActorBehaviorFlags.IsAttacking) != 0)
            return;

        ent.AnimFrame = 0;

        if ((session.Rng.Next() & 7) != 0)
            return;

        if (isMonster)
        {
            ent.AnimFrame = 8;
            ent.AttackCooldown = 14;
            return;
        }

        ent.AnimFrame = 5;
        ent.ActorFlags |= ActorBehaviorFlags.IsAttacking;
        ent.AttackCooldown = 14;
    }

    private void ChaseAndCast(EntMutIdx ent, int speed, bool wandering, bool isMonster)
    {
        if (!wandering)
        {
            if ((ent.ActorFlags & ActorBehaviorFlags.IsBusy) != 0)
                ent.AnimFrame = 0;
            else
            {
                var (nextX, nextY) = nav.ComputeChaseStep(ent, speed);

                if (nav.CanActorStandAt(ent, nextX, nextY))
                    ent.Position = new(nextX, nextY, ent.Position.Z);
            }
        }

        ent.ActorFlags &= ~ActorBehaviorFlags.IsBusy;

        if (IsActorPeaceful(ent) || (ent.Flags & LevelEntFlags.Silenced) != 0)
            return;

        if (!isMonster)
            TryHumanoidRangedOrSpell(ent);
        else
            TryMonsterInnateSpell(ent);
    }

    private void TryHumanoidRangedOrSpell(EntMutIdx ent)
    {
        if ((ent.NpcClassId & 0x1F) == LevelAiRules.ArcherClassIndex
            && (ent.ActorFlags & ActorBehaviorFlags.DroppedWeaponOnSurrender) == 0)
        {
            var beh = ent.ActorBehavior;

            if (beh.RangedCooldown == 0 && nav.CheckActorSeesPlayer(ent) && (session.Rng.Next() % 16) == 0)
            {
                actorCombat.FireHostileArrow(ent);
                beh.RangedCooldown = 24;
                ent.ActorBehavior = beh;
                ent.AttackCooldown = 14;
                return;
            }
        }

        if ((ent.NpcClassId & 0x20) == 0 || !nav.CheckActorSeesPlayer(ent))
            return;

        var picked = actorCombat.PickNpcSpell(ent);

        if (!picked.IsEligible)
            return;

        ent.ActorFlags |= ActorBehaviorFlags.IsBusy;

        if ((session.Rng.Next() % LevelAiRules.SpellCastChanceModulus) != 0)
            return;

        ent.SpellPoints = Math.Max(0, ent.SpellPoints - picked.SpellCost);
        actorCombat.DispatchActorSpell(ent, picked.SpellId);
        ent.AttackCooldown = 22;
    }

    private void TryMonsterInnateSpell(EntMutIdx ent)
    {
        var innateSpells = actorCombat.ResolveInnateSpells(ent);

        if (innateSpells.Length == 0 || !nav.CheckActorSeesPlayer(ent))
            return;

        if (ent.CreatureTypeId == LevelAiRules.MedusaCreatureType
            && (session.Player.Status.StatusFlags & LevelAiRules.PlayerStatusParalyzed) != 0)
        {
            return;
        }

        ent.ActorFlags |= ActorBehaviorFlags.IsBusy;

        if ((session.Rng.Next() % LevelAiRules.SpellCastChanceModulus) != 0)
            return;

        var spellId = innateSpells[session.Rng.Range(0, innateSpells.Length)];
        actorCombat.DispatchActorSpell(ent, spellId);
        ent.AttackCooldown = 24;
    }

    private void UpdatePostThinkFrame(EntMutIdx ent, bool isMonster)
    {
        if (!isMonster && (ent.Flags & LevelEntFlags.Dead) != 0)
        {
            ent.AnimFrame = 255;
            ent.ActorFlags &= ~ActorBehaviorFlags.IsAttacking;
            ent.Flags &= ~LevelEntFlags.Invisible;
            return;
        }

        if (isMonster)
            LevelAiFrameRules.StepMonsterFrame(ent, session.Rng, state.Counters.AiTick, IsActorPeaceful(ent));
        else if ((ent.ActorFlags & ActorBehaviorFlags.IsAttacking) != 0)
        {
            var next = ent.AnimFrame + 1;
            ent.AnimFrame = next;

            if (next >= 9)
            {
                actorCombat.DeliverActorBlow(ent);
                ent.AnimFrame = 8;
                ent.ActorFlags &= ~ActorBehaviorFlags.IsAttacking;
            }
        }
        else if (ent.AnimFrame != 8)
        {
            if ((ent.ActorFlags & ActorBehaviorFlags.IsBusy) == 0 && !IsActorPeaceful(ent))
                ent.AnimFrame = ent.AnimFrame + 1 < 6 ? ent.AnimFrame + 1 : 0;
            else ent.AnimFrame = 0;
        }

        LevelAiRules.UpdateActorViewSector(ent, motor.CameraPosition);

        if (ent.ActorBehavior.ViewSector != 0 && ent.AnimFrame >= (isMonster ? 8 : 6))
            ent.AnimFrame = 0;
    }
}
