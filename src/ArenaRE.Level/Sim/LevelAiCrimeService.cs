namespace ArenaRE;

/// <summary>Handles city guard alerts, delayed guard arrivals, witness crime checks, and NPC pickpocketing.</summary>
[Level]
public class LevelAiCrimeService(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelAiState state,
    LevelAiSlotPool pool,
    LevelAiHumanoidSpawner humanoidSpawner)
{
    /// <summary>Alerts the city watch, scatters street townsfolk, and spawns <paramref name="count"/> city guards.</summary>
    public int AlertCityGuards(int count)
    {
        state.IsCrimeAlertActive = true;
        pool.ScatterNearbyTownsfolk(motor.CameraPosition);
        PlayGuardCallSound(false);
        pool.CalmPeople();

        if (count <= 0)
            return 0;

        var settlementSize = Math.Clamp(session.Geography.Location.LocationKind, 0, 2);
        var toSpawn = Math.Min(count, pool.CountFreeCreatureSlots());
        var spawned = 0;

        for (var i = 0; i < toSpawn; i++)
        {
            if (humanoidSpawner.SpawnCityGuard(settlementSize).IsAlive)
                spawned++;
        }

        return spawned;
    }

    /// <summary>Schedules delayed city guard arrival after 15 ticks when inside a city or guarded interior.</summary>
    public void ScheduleGuardArrival(bool isMurder)
    {
        if (isMurder
            ? state.Counters.Slots.DosCreaturesActiveCount > 0
            : state.Counters.Slots.LatchedNearCreatureCount > 0)
        {
            return;
        }

        if (grid.Meta.AreaKind != ArenaAreaKind.City)
        {
            var bldg = session.Geography.Place.BuildingKind;

            if (grid.Meta.AreaKind != ArenaAreaKind.Interior
                || bldg == WorldGeography.BuildingKindCrypt
                || bldg == WorldGeography.BuildingKindTower)
            {
                return;
            }
        }

        state.IsCrimeAlertActive = true;

        if (!isMurder)
            pool.CalmEveryone();

        state.Counters.PendingGuardDelayTicks = LevelAiRules.GuardDelayTicks;
        state.PendingGuardIsMurder = isMurder;
    }

    /// <summary>Ticks the scheduled city guard arrival countdown, spawning guards on expiry.</summary>
    public void TickGuardCountdown()
    {
        if (state.Counters.PendingGuardDelayTicks <= 0)
            return;

        state.Counters.PendingGuardDelayTicks--;

        if (state.Counters.PendingGuardDelayTicks == 0)
        {
            PlayGuardCallSound(state.PendingGuardIsMurder);
            pool.CalmEveryone();
            humanoidSpawner.SpawnGuards();
        }
    }

    /// <summary>Resolves a world-view pickpocket attempt against <paramref name="npc"/> while preserving session RNG.</summary>
    public bool TryPickpocketTownsfolk(EntMutIdx npc)
    {
        var savedSeed = session.Rng.Seed;
        var result = TryPickpocketNpc(npc, out _, out _, out _);
        session.Rng.Seed = savedSeed;
        return result;
    }

    /// <summary>Resolves a pickpocket attempt against <paramref name="npc"/>, alerting guards on witnessed failure.</summary>
    public bool TryPickpocketNpc(EntMutIdx npc, out string message, out int stolenGold, out bool guardsAlerted)
    {
        stolenGold = 0;
        guardsAlerted = false;

        if (!npc.IsAlive || (npc.Flags & LevelEntFlags.Dead) != 0)
        {
            message = "There is no one there to pickpocket.";
            return false;
        }

        var player = session.Player;
        var rng = session.Rng;
        var chance = ComputePickpocketChance(npc);

        if (rng.Next() % 100 <= chance)
        {
            if (rng.Next() >= LevelAiRules.StealMaxGoldThreshold)
            {
                message = "You find nothing of value.";
                return true;
            }

            stolenGold = rng.Range(0, 4) + 1;
            player.Status.Gold += (uint)stolenGold;

            if (npc.GoldAmount > 0)
                npc.GoldAmount = Math.Max(0, npc.GoldAmount - stolenGold);

            message = $"You lift {stolenGold} gold piece{(stolenGold == 1 ? string.Empty : "s")}.";
            return true;
        }

        if (rng.Next() % 100 < 100 - chance)
        {
            guardsAlerted = true;
            ScheduleGuardArrival(false);
            message = string.Empty;
        }
        else
        {
            message = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.StealFailMessage;
            motor.ShowMessage(message, 45);
        }

        return false;
    }

    private int ComputePickpocketChance(EntMutIdx npc)
    {
        var player = session.Player;
        var locationKind = Math.Clamp(session.Geography.Location.LocationKind, 0, 3);
        var lockLevel = Math.Max(1, 4 - locationKind);
        var denom = (uint)(lockLevel * 100);
        var attrSum = player.Attributes.Attrs256[(int)PlayerAttribute.Agility]
            + player.Attributes.Attrs256[(int)PlayerAttribute.Luck];
        var scaled = ArenaRng.Scale256ToPercentSigned(attrSum);
        var divisors = content.Catalog.Tables.Items.ClassLockpickDivisors;
        var classDivisor = divisors[Math.Clamp(player.Identity.ClassIndex, 0, divisors.Length - 1)];
        var classQuot = Math.Max(0, scaled / Math.Max(1, (int)classDivisor));
        var prodLo = (ushort)(classQuot * Math.Max(1, player.Identity.Level + 1));
        var rawChance = (uint)prodLo * 100u / denom;
        return Math.Clamp((int)(rawChance & 0xFFFFu), 0, 100);
    }

    private void PlayGuardCallSound(bool isMurder)
    {
        var aiCat = content.Catalog.Tables.Domains.LevelSim.CombatAndAi;
        var voc = isMurder ? aiCat.GuardMurderSoundFile : aiCat.GuardCallSoundFile;

        if (!string.IsNullOrWhiteSpace(voc))
            sounds.Enqueue(voc, 1.0f);
    }
}
