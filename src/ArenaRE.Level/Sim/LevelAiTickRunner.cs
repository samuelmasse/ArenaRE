namespace ArenaRE;

/// <summary>Orchestrates one complete AI simulation tick: timers, guards, 23-slot loop, voices, auras, and encounters.</summary>
[Level]
public class LevelAiTickRunner(
    LevelActorBag actors,
    LevelAiState state,
    LevelAiCrimeService crime,
    LevelAiActorCombat actorCombat,
    LevelAiEncounterDirector encounters,
    LevelAiSlotLoop slotLoop,
    LevelAiTownsfolkStepper townsfolk)
{
    /// <summary>Advances the full per-tick actor loop by <paramref name="elapsedMinutes"/> game minutes.</summary>
    public void StepTick(int elapsedMinutes)
    {
        if (state.Counters.VocalCooldownTicks > 0)
            state.Counters.VocalCooldownTicks--;

        if (state.Counters.CalmTimerTicks > 0)
            state.Counters.CalmTimerTicks--;

        crime.TickGuardCountdown();

        state.IsHostileClose = false;
        state.Counters.ActiveCreatureCount = 0;
        state.Counters.DosCreaturesActiveCount = 0;

        var (nearCreatures, nearPos, nearSound) = slotLoop.StepAllSlots(elapsedMinutes, townsfolk.StepTownsfolk);

        if (nearCreatures > 0)
            actorCombat.MaybePlayNearbyCreatureSound(nearPos, nearSound);

        if (elapsedMinutes > 0)
        {
            var clampedMinutes = Math.Min(elapsedMinutes, 12);

            for (var m = 0; m < clampedMinutes; m++)
            {
                actorCombat.ApplyCreatureAuras(actors.Ents);
                encounters.StepRandomEncounterMinute();
            }
        }

        state.Counters.AiTick++;
    }
}
