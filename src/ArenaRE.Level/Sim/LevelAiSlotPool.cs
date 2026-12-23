namespace ArenaRE;

/// <summary>Manages the 23-slot actor table, tile occupancy tracking, calming, and disposal.</summary>
[Level]
public class LevelAiSlotPool(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelEntArena arena,
    LevelActorBag actors,
    LevelActorSlotIndex actorSlots,
    LevelActorOccupancy occupancy,
    LevelAiState state)
{
    /// <summary>Returns whether any living hostile creature is within active radius of <paramref name="cameraPos"/>.</summary>
    public bool HasHostileEnemiesNearby(Vec3i cameraPos)
    {
        var list = actors.Ents;

        for (var i = 0; i < list.Length; i++)
        {
            var ent = list[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) != 0 || (ent.Flags & LevelEntFlags.Hostile) == 0)
                continue;

            if (LevelAiRules.ApproxDist(ent.Position, cameraPos) < LevelAiRules.CreatureActiveRadius)
                return true;
        }

        return false;
    }

    /// <summary>Disposes any actor Ents that surrendered during the prior tick before rebuilding active slots.</summary>
    public void DisposeSurrenderedActors()
    {
        var list = actors.Ents;
        var toDispose = new List<EntMutIdx>();

        for (var i = 0; i < list.Length; i++)
        {
            var ent = list[i];

            if (ent.IsAlive && (ent.Flags & LevelEntFlags.Surrendered) != 0)
                toDispose.Add(ent);
        }

        for (var i = 0; i < toDispose.Count; i++)
            arena.TryDispose(toDispose[i]);
    }

    /// <summary>Assigns free actor slots to any unslotted live actors and latches slot 15's encounter creature type.</summary>
    public void SyncActorSlots()
    {
        if (actorSlots.TryGet(LevelAiRules.MaxTownsfolkSlots, out var firstCreature))
            state.Counters.DosSlot0CreatureType = LevelAiRules.GetEncounterCreatureType(firstCreature);

        var list = actors.Ents;

        for (var i = 0; i < list.Length; i++)
        {
            var ent = list[i];

            if (ent.IsAlive && !ent.HasActorSlot)
                AssignActorSlot(ent);
        }
    }

    /// <summary>Assigns an actor slot (0..14 townsfolk, 15..22 creatures) to <paramref name="ent"/> if unslotted.</summary>
    public void AssignActorSlot(EntMutIdx ent)
    {
        if (ent.HasActorSlot && (uint)ent.ActorSlot < LevelAiRules.MaxActorSlots)
        {
            if (ent.ActorSlot == LevelAiRules.MaxTownsfolkSlots)
                state.Counters.DosSlot0CreatureType = LevelAiRules.GetEncounterCreatureType(ent);

            return;
        }

        var start = ent.Kind == LevelEntKind.Townsfolk ? 0 : LevelAiRules.MaxTownsfolkSlots;
        var end = ent.Kind == LevelEntKind.Townsfolk ? LevelAiRules.MaxTownsfolkSlots : LevelAiRules.MaxActorSlots;

        if (actorSlots.TryFindFirstFree(start, end, out var slot))
        {
            ent.ActorSlot = slot;

            if (slot == LevelAiRules.MaxTownsfolkSlots)
                state.Counters.DosSlot0CreatureType = LevelAiRules.GetEncounterCreatureType(ent);
        }
    }

    /// <summary>Registers a freshly spawned creature's slot, carryover animation frame, and active occupancy square.</summary>
    public void RegisterSpawnedCreature(EntMutIdx ent, int placedSq, bool clearFightOutfitIfFirst)
    {
        AssignActorSlot(ent);

        if (ent.HasActorSlot && (uint)ent.ActorSlot < LevelAiRules.MaxActorSlots)
            ent.AnimFrame = session.State.Carryover.ActorSlotFrames[ent.ActorSlot];

        occupancy.HasActiveSquares = true;

        if (clearFightOutfitIfFirst && state.Counters.DosCreaturesActiveCount == 0)
            state.ActiveFightHumanoidOutfit = default;

        if ((uint)state.Counters.DosCreaturesActiveCount < LevelAiRules.MaxActiveCreatures)
            occupancy.SetActiveSquare(state.Counters.DosCreaturesActiveCount, placedSq);

        state.Counters.DosCreaturesActiveCount++;
        state.OccupiedSquares.Add(placedSq);
        state.Counters.ActiveCreatureCount++;
    }

    /// <summary>Counts empty slots in the 15..22 creature actor slot pool.</summary>
    public int CountFreeCreatureSlots()
    {
        SyncActorSlots();
        var free = 0;

        for (var slot = LevelAiRules.MaxTownsfolkSlots; slot < LevelAiRules.MaxActorSlots; slot++)
        {
            if (!actorSlots[slot].IsAlive)
                free++;
        }

        return free;
    }

    /// <summary>Returns the creature type ID from the first active creature slot, or 0 if no encounter is active.</summary>
    public int GetActiveEncounterType()
    {
        SyncActorSlots();

        if (state.Counters.DosCreaturesActiveCount > 0 && state.Counters.DosSlot0CreatureType != 0)
            return state.Counters.DosSlot0CreatureType;

        for (var slot = LevelAiRules.MaxTownsfolkSlots; slot < LevelAiRules.MaxActorSlots; slot++)
        {
            var ent = actorSlots[slot];

            if (!ent.IsAlive)
                continue;

            if ((ent.Flags & LevelEntFlags.Dead) != 0
                || (ent.Flags & LevelEntFlags.Alerted) != 0
                || (ent.HasActorFlags && (ent.ActorFlags & ActorBehaviorFlags.IsActiveSlot) != 0))
            {
                return LevelAiRules.GetEncounterCreatureType(ent);
            }
        }

        return 0;
    }

    /// <summary>Recounts living or dead creature Ents occupying slots 15..22.</summary>
    public void RecountDosActiveCreatures()
    {
        var count = 0;

        for (var slot = LevelAiRules.MaxTownsfolkSlots; slot < LevelAiRules.MaxActorSlots; slot++)
        {
            if (actorSlots[slot].IsAlive)
                count++;
        }

        state.Counters.DosCreaturesActiveCount = count;
    }

    /// <summary>Tests whether <paramref name="packedTile"/> is occupied by a living actor and updates <c>DosOccupant</c>.</summary>
    public bool IsSquareOccupied(int packedTile)
    {
        grid.Meta.DosOccupant = 0xFFFF;
        var occupied = state.OccupiedSquares;

        for (var i = 0; i < occupied.Count; i++)
        {
            if (occupied[i] != packedTile)
                continue;

            grid.Meta.DosOccupant = LevelAiRules.FindOccupantSlot(actors.Ents, packedTile);
            return true;
        }

        return false;
    }

    /// <summary>Records the actor's final animation frame into slot carryover and disposes the Ent.</summary>
    public void DisposeSteppedActor(EntMutIdx ent)
    {
        if (ent.HasActorSlot && (uint)ent.ActorSlot < LevelAiRules.MaxActorSlots)
        {
            var slot = ent.ActorSlot;
            state.DosSlotLastAnimFrame[slot] = ent.AnimFrame;

            if ((uint)slot < (uint)session.State.Carryover.ActorSlotFrames.Length)
                session.State.Carryover.ActorSlotFrames[slot] = ent.AnimFrame;
        }

        arena.TryDispose(ent);
    }

    /// <summary>Clears the active-slot and alerted flags on <paramref name="ent"/> and decrements active count.</summary>
    public void ReleaseActiveSlot(EntMutIdx ent)
    {
        if ((ent.ActorFlags & ActorBehaviorFlags.IsActiveSlot) == 0)
            return;

        if (ent.HasActorSlot && (uint)ent.ActorSlot < LevelAiRules.MaxActorSlots)
            state.DosSlotLastAnimFrame[ent.ActorSlot] = ent.AnimFrame;

        ent.ActorFlags &= ~ActorBehaviorFlags.IsActiveSlot;
        ent.Flags &= ~LevelEntFlags.Alerted;

        if (state.Counters.ActiveCreatureCount > 0)
            state.Counters.ActiveCreatureCount--;
    }

    /// <summary>Releases a creature out of active range, restoring its flat source onto the wall plane if applicable.</summary>
    public void ReleaseFarCreature(EntMutIdx ent)
    {
        ReleaseActiveSlot(ent);
        ent.Flags &= ~(LevelEntFlags.Alerted | LevelEntFlags.Paralyzed | LevelEntFlags.Silenced);

        var origin = ent.ActorSpawnOrigin;
        var isLiveFlatCreature = (session.State.Flags.GameFlags & LevelClockRules.GameFlagClearOnEncounter) != 0
            && (ent.Flags & LevelEntFlags.Dead) == 0;

        if (isLiveFlatCreature)
        {
            var flatByte = session.State.Carryover.SavedFlatCreatureByte != 0
                ? session.State.Carryover.SavedFlatCreatureByte
                : origin.FlatSourceByte;

            if (flatByte != 0
                && LevelAiRules.TryFindFreeSquareAround(
                    grid.WallPlane, grid.Meta.MapSize, ent.Position.X >> 7, ent.Position.Y >> 7, out var freeX, out var freeY))
            {
                grid.SetWall(freeX, freeY, (ushort)(0x8200 | flatByte));
            }
        }

        if (origin.FlatSourceByte != 0)
        {
            origin.FlatSourceByte = 0;
            ent.ActorSpawnOrigin = origin;
        }

        ClearActorActiveEffects(ent);
        DisposeSteppedActor(ent);

        if (isLiveFlatCreature)
            RecountDosActiveCreatures();
    }

    /// <summary>Ends active combat alerts and clears active creature and townsfolk slots.</summary>
    public void CalmEveryone()
    {
        var list = actors.Ents;

        for (var i = list.Length - 1; i >= 0; i--)
        {
            var ent = list[i];

            if (!ent.IsAlive || (ent.Flags & (LevelEntFlags.Dead | LevelEntFlags.Shopkeeper)) != 0)
                continue;

            DisposeSteppedActor(ent);
        }

        ResetActiveEncounterTracking(true);
    }

    /// <summary>Clears active street townsfolk slots while preserving corpses and shopkeepers.</summary>
    public void CalmPeople()
    {
        var list = actors.Ents;

        for (var i = list.Length - 1; i >= 0; i--)
        {
            var ent = list[i];

            if (!ent.IsAlive || ent.Kind != LevelEntKind.Townsfolk
                || (ent.Flags & (LevelEntFlags.Dead | LevelEntFlags.Shopkeeper)) != 0)
            {
                continue;
            }

            DisposeSteppedActor(ent);
        }

        state.Counters.DosPeopleActiveCount = 0;
    }

    /// <summary>Scatters non-shopkeeper townsfolk within active townsfolk radius of <paramref name="cameraPos"/>.</summary>
    public void ScatterNearbyTownsfolk(Vec3i cameraPos)
    {
        var list = actors.Ents;

        for (var i = 0; i < list.Length; i++)
        {
            var ent = list[i];

            if (!ent.IsAlive || ent.Kind != LevelEntKind.Townsfolk
                || (ent.Flags & (LevelEntFlags.Dead | LevelEntFlags.Shopkeeper)) != 0)
            {
                continue;
            }

            if (LevelAiRules.ApproxDist(ent.Position, cameraPos) < LevelAiRules.TownsfolkActiveRadius)
            {
                EnsureActorComponents(ent);
                ent.ActorFlags = (ent.ActorFlags | ActorBehaviorFlags.IsFleeing) & ~ActorBehaviorFlags.IsBusy;
                var beh = ent.ActorBehavior;
                beh.TalkHoldTicks = 0;
                ent.ActorBehavior = beh;
            }
        }
    }

    /// <summary>Disposes all active actors and resets encounter counters before resting.</summary>
    public void ClearAllActorsForRest()
    {
        DisposeAllActors();
        ResetActiveEncounterTracking(true);
    }

    /// <summary>Disposes all active actors on an in-place floor reload while keeping latched presence counts until the next tick.</summary>
    public void ClearActorsForInPlaceFloorChange()
    {
        DisposeAllActors();
        ResetActiveEncounterTracking(false);
    }

    private void DisposeAllActors()
    {
        var list = actors.Ents;
        var pendingDisposals = new List<EntMutIdx>(list.Length);

        for (var i = 0; i < list.Length; i++)
            pendingDisposals.Add(list[i]);

        for (var i = 0; i < pendingDisposals.Count; i++)
        {
            var ent = pendingDisposals[i];

            if (!ent.IsAlive)
                continue;

            if (ent.HasActorSlot && (uint)ent.ActorSlot < LevelAiRules.MaxActorSlots)
            {
                state.DosSlotLastAnimFrame[ent.ActorSlot] = ent.AnimFrame;

                if (ent.ActorSlot >= LevelAiRules.MaxTownsfolkSlots)
                    ClearActorActiveEffects(ent);
            }

            arena.TryDispose(ent);
        }
    }

    /// <summary>Ensures <paramref name="ent"/> has initialized AI components.</summary>
    public void EnsureActorComponents(EntMutIdx ent) => LevelAiActorHydrator.EnsureActorComponents(ent, content.Catalog);

    /// <summary>Restores checkpointed AI combat flags onto <paramref name="ent"/>.</summary>
    public void RestoreActorCombatFlags(EntMutIdx ent, bool isAttacking, bool seesPlayer, bool deathSoundPlayed) =>
        LevelAiActorHydrator.RestoreActorCombatFlags(ent, content.Catalog, isAttacking, seesPlayer, deathSoundPlayed);

    /// <summary>Restores checkpointed wall-plane flat source metadata onto <paramref name="ent"/>.</summary>
    public void RestoreActorFlatSource(EntMutIdx ent, byte flatSourceByte, int flatSourceTileKey)
    {
        LevelAiActorHydrator.RestoreActorFlatSource(ent, content.Catalog, flatSourceByte, flatSourceTileKey);

        if (flatSourceByte != 0 && session.State.Carryover.SavedFlatCreatureByte == 0)
            session.State.Carryover.SavedFlatCreatureByte = flatSourceByte;
    }

    /// <summary>Clears active effect slots targeting <paramref name="ent"/> and marks the HUD portrait dirty.</summary>
    public void ClearActorActiveEffects(EntMutIdx ent)
    {
        if (!ent.IsAlive)
            return;

        ushort recordId;

        if (ent.HasActorSlot && ent.ActorSlot >= LevelAiRules.MaxTownsfolkSlots)
            recordId = (ushort)((ent.ActorSlot - LevelAiRules.MaxTownsfolkSlots) * 0x041E);
        else if (ent.HasActorMagic)
            recordId = ent.ActorMagic.Profile.RecordId;
        else
            return;

        ClearCreatureEffectSlotsForRecord(recordId);
    }

    private void ClearCreatureEffectSlotsForRecord(ushort recordId)
    {
        var slots = session.Player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (slot.Identity.IsActive
                && slot.Target.Segment == LevelMagicConstants.CreatureTargetSegment
                && slot.Target.Offset == recordId)
            {
                slot.Clear();
                session.Player.Hud.HudPortraitDirty = true;
            }
        }
    }

    private void ResetActiveEncounterTracking(bool clearLatchedCounts)
    {
        state.Counters.ActiveCreatureCount = 0;

        if (clearLatchedCounts)
        {
            state.Counters.DosCreaturesActiveCount = 0;
            state.Counters.LatchedNearCreatureCount = 0;
        }

        state.ActiveFightHumanoidOutfit = default;
        occupancy.ClearActiveSquares();
        state.IsHostileClose = false;
    }
}
