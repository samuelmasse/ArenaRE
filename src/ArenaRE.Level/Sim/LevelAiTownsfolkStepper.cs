namespace ArenaRE;

/// <summary>Steps street townsfolk fleeing, greeting, cardinal patrolling, respawning, and frame animation.</summary>
[Level]
public class LevelAiTownsfolkStepper(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelAiState state,
    LevelAiSlotPool pool,
    LevelAiNavigation nav)
{
    /// <summary>Advances one townsperson Ent for the current simulation tick.</summary>
    public void StepTownsfolk(EntMutIdx ent)
    {
        pool.EnsureActorComponents(ent);

        if (grid.Meta.AreaKind == ArenaAreaKind.City && session.Clock.IsNight
            && (ent.Flags & LevelEntFlags.Shopkeeper) == 0)
        {
            pool.DisposeSteppedActor(ent);
            return;
        }

        StepTownsfolkIntent(ent);

        if (LevelAiRules.ApproxDist(ent.Position, motor.CameraPosition) >= LevelAiRules.TownsfolkActiveRadius)
        {
            if (grid.Meta.AreaKind == ArenaAreaKind.City
                || (grid.Meta.AreaKind == ArenaAreaKind.Wilderness && nav.IsWildQuarterInhabited()))
            {
                nav.RespawnActorNearPlayer(ent);
                ent.ActorFlags &= ~(ActorBehaviorFlags.IsFleeing | ActorBehaviorFlags.IsBusy);
            }
            else return;
        }

        AnimateTownsfolkFrame(ent);
        LevelAiRules.SyncActorRenderFlags(ent);
    }

    private void StepTownsfolkIntent(EntMutIdx ent)
    {
        var dist = LevelAiRules.ApproxDist(ent.Position, motor.CameraPosition);

        if ((ent.ActorFlags & ActorBehaviorFlags.IsFleeing) != 0)
        {
            StepTownsfolkFlee(ent, dist);
            return;
        }

        if (ent.ActorBehavior.TalkHoldTicks > 0)
        {
            var beh = ent.ActorBehavior;
            beh.TalkHoldTicks--;
            ent.ActorBehavior = beh;
            ent.Heading = LevelCombatMath.ComputeHeading(
                ent.Position.X, ent.Position.Y, motor.CameraPosition.X, motor.CameraPosition.Y);
            ent.ActorFlags |= ActorBehaviorFlags.IsBusy;
            return;
        }

        if (dist < LevelAiRules.IdleGreetRange
            && !motor.IsWeaponDrawn
            && (session.Player.Status.TimedSpellFlags & LevelAiRules.PlayerTimedFlagInvisible) == 0)
        {
            ent.ActorFlags |= ActorBehaviorFlags.IsBusy;

            if (ent.AnimFrame < 6)
                ent.AnimFrame = 6;

            return;
        }

        StepTownsfolkIdleWalk(ent);
    }

    private void StepTownsfolkFlee(EntMutIdx ent, int dist)
    {
        if (dist >= 0x0700 && !state.IsCrimeAlertActive)
        {
            ent.ActorFlags &= ~ActorBehaviorFlags.IsFleeing;
            return;
        }

        var awayHeading = (LevelCombatMath.ComputeHeading(
            ent.Position.X, ent.Position.Y, motor.CameraPosition.X, motor.CameraPosition.Y) + 256) & LevelAiRules.HeadingMask;
        ent.Heading = awayHeading;
        var fleeMove = nav.MoveActorStep(ent, awayHeading, 24);

        if (fleeMove.CanStand)
        {
            ent.Position = new(fleeMove.WorldX, fleeMove.WorldY, ent.Position.Z);
            return;
        }

        var side = nav.MoveActorStep(ent, (awayHeading + 128) & LevelAiRules.HeadingMask, 24);

        if (side.CanStand)
            ent.Position = new(side.WorldX, side.WorldY, ent.Position.Z);
    }

    private void StepTownsfolkIdleWalk(EntMutIdx ent)
    {
        ent.ActorFlags &= ~ActorBehaviorFlags.IsBusy;
        var heading = ent.Heading & LevelAiRules.HeadingMask;
        int alongCoord;

        if ((heading & 0x0080) == 0)
        {
            ent.Position = new((ent.Position.X & ~0x7F) + 64, ent.Position.Y, ent.Position.Z);
            alongCoord = ent.Position.Y & 0x7F;
        }
        else
        {
            ent.Position = new(ent.Position.X, (ent.Position.Y & ~0x7F) + 64, ent.Position.Z);
            alongCoord = ent.Position.X & 0x7F;
        }

        if (alongCoord is >= LevelAiRules.IdleTurnBandMin and <= LevelAiRules.IdleTurnBandMax
            && nav.IsSquareAheadBlocked(ent))
        {
            var turn = (session.Rng.Next() & 0x8000) != 0 ? -0x0080 : 0x0080;
            ent.Heading = (heading + turn) & LevelAiRules.HeadingMask;
            return;
        }

        var (dx, dy) = LevelAiRules.IdleWalkSteps[(heading >> 7) & 3];
        ent.Position = new((ushort)(ent.Position.X + dx), (ushort)(ent.Position.Y + dy), ent.Position.Z);
    }

    private void AnimateTownsfolkFrame(EntMutIdx ent)
    {
        if ((ent.ActorFlags & ActorBehaviorFlags.IsBusy) == 0)
        {
            var nextFrame = ent.AnimFrame + 1;
            ent.AnimFrame = nextFrame >= 6 ? 0 : nextFrame;
            LevelAiRules.UpdateActorViewSector(ent, motor.CameraPosition);

            if (ent.ActorBehavior.ViewSector != 0 && ent.AnimFrame >= 6)
                ent.AnimFrame = 0;

            return;
        }

        if (ent.AnimFrame <= 6)
        {
            if ((session.Rng.Next() & 7) == 0)
                ent.AnimFrame++;
        }
        else if ((state.Counters.AiTick & 7) == 0)
            ent.AnimFrame = ent.AnimFrame + 1 > 8 ? 6 : ent.AnimFrame + 1;

        var beh = ent.ActorBehavior;
        beh.ViewSector = 0;
        ent.ActorBehavior = beh;
    }
}
