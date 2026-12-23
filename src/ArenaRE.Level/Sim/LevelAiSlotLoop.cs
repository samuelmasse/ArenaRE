namespace ArenaRE;

/// <summary>Runs the 23-slot actor occupancy rebuild, lazy wake pass, and per-slot AI stepping loop.</summary>
[Level]
public class LevelAiSlotLoop(
    WorldSession session,
    LevelPlayerMotor motor,
    LevelActorSlotIndex actorSlots,
    LevelActorOccupancy occupancy,
    LevelCombatSystem combat,
    LevelAiState state,
    LevelAiSlotPool pool,
    LevelAiActorStepper creatureStepper)
{
    /// <summary>Rebuilds occupied squares, wakes nearby dormant creatures, and steps all 23 actor slots.</summary>
    public (int NearCreatures, Vec3i NearPos, string NearSound) StepAllSlots(
        int elapsedMinutes, Action<EntMutIdx> stepTownsfolk)
    {
        var nearCreatures = 0;
        var nearPos = default(Vec3i);
        var nearSound = string.Empty;
        RebuildOccupiedSquaresAndPoolCap(ref nearCreatures, ref nearPos, ref nearSound);

        for (var slot = 0; slot < LevelAiRules.MaxActorSlots; slot++)
        {
            var ent = actorSlots[slot];

            if (!ent.IsAlive)
            {
                combat.RemoveBloodEffectForActorSlot(slot);
                continue;
            }

            if (slot < LevelAiRules.MaxTownsfolkSlots)
                state.Counters.Slots.DosPeopleActiveCount++;
            else
            {
                state.Counters.Slots.DosCreaturesActiveCount++;
                occupancy.SetActiveSquare(slot - LevelAiRules.MaxTownsfolkSlots, -1);
            }

            var ownSquare = LevelAiRules.PackTileSquare(ent.Position.X, ent.Position.Y);

            if ((ent.Flags & LevelEntFlags.Dead) == 0)
                state.RemoveOccupiedSquare(ownSquare);

            if ((ent.Flags & LevelEntFlags.Dead) != 0 && ((ent.Flags & LevelEntFlags.Humanoid) == 0 || ent.AnimFrame == 255))
                creatureStepper.StepDeadActor(ent, elapsedMinutes);
            else if (ent.Kind == LevelEntKind.Townsfolk)
                stepTownsfolk(ent);
            else creatureStepper.StepCreature(ent, elapsedMinutes);

            UpdatePostStepSlotState(slot, ent);
        }

        return (nearCreatures, nearPos, nearSound);
    }

    private void RebuildOccupiedSquaresAndPoolCap(
        ref int nearCreatures, ref Vec3i nearPos, ref string nearSound)
    {
        pool.DisposeSurrenderedActors();
        pool.SyncActorSlots();
        state.OccupiedSquares.Clear();
        occupancy.HasActiveSquares = true;
        occupancy.ClearActiveSquares();

        for (var slot = 0; slot < LevelAiRules.MaxActorSlots; slot++)
        {
            var ent = actorSlots[slot];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) != 0)
                continue;

            var sq = LevelAiRules.PackTileSquare(ent.Position.X, ent.Position.Y);
            state.OccupiedSquares.Add(sq);

            if (slot >= LevelAiRules.MaxTownsfolkSlots)
            {
                occupancy.SetActiveSquare(slot - LevelAiRules.MaxTownsfolkSlots, sq);

                if ((ent.Flags & LevelEntFlags.Surrendered) == 0)
                    state.Counters.Slots.LatchedNearCreatureCount++;
            }

            if (ent.Kind != LevelEntKind.Creature)
                continue;

            pool.EnsureActorComponents(ent);

            if ((ent.ActorFlags & ActorBehaviorFlags.IsActiveSlot) != 0 && (ent.Flags & LevelEntFlags.Alerted) != 0)
                state.Counters.Slots.ActiveCreatureCount++;
        }

        WakeNearbyCreatures(ref nearCreatures, ref nearPos, ref nearSound);
    }

    private void WakeNearbyCreatures(ref int nearCreatures, ref Vec3i nearPos, ref string nearSound)
    {
        for (var slot = LevelAiRules.MaxTownsfolkSlots; slot < LevelAiRules.MaxActorSlots; slot++)
        {
            var ent = actorSlots[slot];

            if (!ent.IsAlive || ent.Kind != LevelEntKind.Creature || (ent.Flags & LevelEntFlags.Dead) != 0)
                continue;

            var dist = LevelAiRules.ApproxDist(ent.Position, motor.CameraPosition);
            pool.EnsureActorComponents(ent);

            if (dist < LevelAiRules.CreatureActiveRadius
                && (ent.ActorFlags & ActorBehaviorFlags.IsActiveSlot) == 0
                && state.Counters.Slots.ActiveCreatureCount < LevelAiRules.MaxActiveCreatures)
            {
                ent.ActorFlags |= ActorBehaviorFlags.IsActiveSlot;
                ent.Flags |= LevelEntFlags.Alerted;
                state.Counters.Slots.ActiveCreatureCount++;
            }

            if ((ent.ActorFlags & ActorBehaviorFlags.IsActiveSlot) != 0)
            {
                nearCreatures++;
                nearPos = ent.Position;

                if ((ent.Flags & LevelEntFlags.Humanoid) == 0)
                    nearSound = creatureStepper.ResolveMonsterSoundName(ent.CreatureTypeId);
            }
        }
    }

    private void UpdatePostStepSlotState(int slot, EntMutIdx ent)
    {
        if (!ent.IsAlive)
        {
            if (slot >= LevelAiRules.MaxTownsfolkSlots)
                occupancy.SetActiveSquare(slot - LevelAiRules.MaxTownsfolkSlots, -1);

            return;
        }

        state.DosSlotLastAnimFrame[slot] = ent.AnimFrame;

        if ((uint)slot < (uint)session.State.Carryover.ActorSlotFrames.Length)
            session.State.Carryover.ActorSlotFrames[slot] = ent.AnimFrame;

        if ((ent.Flags & LevelEntFlags.Dead) == 0)
        {
            var sq = LevelAiRules.PackTileSquare(ent.Position.X, ent.Position.Y);
            state.OccupiedSquares.Add(sq);

            if (slot >= LevelAiRules.MaxTownsfolkSlots)
                occupancy.SetActiveSquare(slot - LevelAiRules.MaxTownsfolkSlots, sq);
        }
        else if (slot >= LevelAiRules.MaxTownsfolkSlots)
            occupancy.SetActiveSquare(slot - LevelAiRules.MaxTownsfolkSlots, -1);
    }
}
