namespace ArenaRE;

/// <summary>Pure actor-span queries, townsfolk scattering, slot frame carryover, and counter reset helpers.</summary>
public static class LevelAiSlotRules
{
    /// <summary>Returns whether any living hostile actor in <paramref name="ents"/> is within creature active radius.</summary>
    public static bool HasHostileEnemiesNearby(ReadOnlySpan<EntMutIdx> ents, Vec3i cameraPos)
    {
        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) != 0 || (ent.Flags & LevelEntFlags.Hostile) == 0)
                continue;

            if (LevelAiRules.ApproxDist(ent.Position, cameraPos) < LevelAiRules.CreatureActiveRadius)
                return true;
        }

        return false;
    }

    /// <summary>Collects all living surrendered actor Ents from <paramref name="ents"/> for disposal.</summary>
    public static List<EntMutIdx> CollectSurrenderedActors(ReadOnlySpan<EntMutIdx> ents)
    {
        var toDispose = new List<EntMutIdx>();

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive && (ent.Flags & LevelEntFlags.Surrendered) != 0)
                toDispose.Add(ent);
        }

        return toDispose;
    }

    /// <summary>Marks nearby non-shopkeeper townsfolk as fleeing and clears their talk-hold timers.</summary>
    public static void ScatterNearbyTownsfolk(ReadOnlySpan<EntMutIdx> ents, Vec3i cameraPos, ExeDataCatalog catalog)
    {
        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || ent.Kind != LevelEntKind.Townsfolk
                || (ent.Flags & (LevelEntFlags.Dead | LevelEntFlags.Shopkeeper)) != 0)
            {
                continue;
            }

            if (LevelAiRules.ApproxDist(ent.Position, cameraPos) < LevelAiRules.TownsfolkActiveRadius)
            {
                LevelAiActorHydrator.EnsureActorComponents(ent, catalog);
                ent.ActorFlags = (ent.ActorFlags | ActorBehaviorFlags.IsFleeing) & ~ActorBehaviorFlags.IsBusy;
                var beh = ent.ActorBehavior;
                beh.TalkHoldTicks = 0;
                ent.ActorBehavior = beh;
            }
        }
    }

    /// <summary>Latches an actor's last animation frame into both local slot history and session carryover arrays.</summary>
    public static void RecordDisposedSlotFrame(int[] slotLastFrames, int[] carryoverSlotFrames, EntMutIdx ent)
    {
        if (!ent.HasActorSlot || (uint)ent.ActorSlot >= LevelAiRules.MaxActorSlots)
            return;

        var slot = ent.ActorSlot;
        slotLastFrames[slot] = ent.AnimFrame;

        if ((uint)slot < (uint)carryoverSlotFrames.Length)
            carryoverSlotFrames[slot] = ent.AnimFrame;
    }

    /// <summary>Resets active creature slot counters when ending an encounter or clearing actors.</summary>
    public static void ResetEncounterCounters(ref AiSlotCounts slots, bool clearLatchedCounts)
    {
        slots.ActiveCreatureCount = 0;

        if (clearLatchedCounts)
        {
            slots.DosCreaturesActiveCount = 0;
            slots.LatchedNearCreatureCount = 0;
        }
    }
}
