namespace ArenaRE;

/// <summary>Level-scoped AI facade coordinating actor stepping, encounters, city guards, and pickpocketing.</summary>
[Level]
public class LevelAiSystem(
    LevelAiState state,
    LevelAiSlotPool pool,
    LevelAiEncounterDirector encounters,
    LevelAiCrimeService crime,
    LevelAiTickRunner tickRunner)
{
    /// <summary>Gets the count of currently active alerted creature slots (0..8).</summary>
    public int ActiveCreatureCount => state.Counters.Slots.ActiveCreatureCount;

    /// <summary>Gets the DOS active townsfolk slot count (0..15) tracked for classic save-load carryover.</summary>
    public int ActivePeopleCount => state.Counters.Slots.DosPeopleActiveCount;

    /// <summary>Gets the count of living non-surrendered creature slots latched at the most recent AI tick.</summary>
    public int LatchedNearCreatureCount => state.Counters.Slots.LatchedNearCreatureCount;

    /// <summary>Gets whether any living hostile actor is currently within melee reach.</summary>
    public bool IsHostileClose => state.IsHostileClose;

    /// <summary>Gets remaining ticks before scheduled city guards arrive.</summary>
    public int PendingGuardDelayTicks => state.Counters.PendingGuardDelayTicks;

    /// <summary>Gets the last Jagar Tharn warning text ID triggered by a main-quest encounter, or 0 if none.</summary>
    public int LastJagarWarningTextId => state.LastJagarWarningTextId;

    /// <summary>Gets or sets the 3D loop frame counter controlling monster walk-frame parity.</summary>
    public int FrameCounter
    {
        get => state.Counters.AiTick;
        set => state.Counters.AiTick = value;
    }

    /// <summary>Gets or sets the calm timer in ticks overriding invisibility peace checks.</summary>
    public int CalmTimerTicks
    {
        get => state.Counters.CalmTimerTicks;
        set => state.Counters.CalmTimerTicks = Math.Max(0, value);
    }

    /// <summary>Gets or sets whether a city crime alert is currently active.</summary>
    public bool IsCrimeAlertActive
    {
        get => state.IsCrimeAlertActive;
        set => state.IsCrimeAlertActive = value;
    }

    /// <summary>Gets or sets whether scripted or random encounter spawning is temporarily locked.</summary>
    public bool EncounterLocked
    {
        get => state.EncounterLocked;
        set => state.EncounterLocked = value;
    }

    /// <summary>Gets or sets whether the next random encounter triggers a main-quest Jagar Tharn warning.</summary>
    public bool MainQuestEncounterPending
    {
        get => encounters.MainQuestEncounterPending;
        set => encounters.MainQuestEncounterPending = value;
    }

    /// <summary>Consumes and clears the pending Jagar Tharn warning text ID, or returns 0 if none.</summary>
    public int ConsumeLastJagarWarningTextId() => state.ConsumeLastJagarWarningTextId();

    /// <summary>Returns whether any living hostile creature is active nearby.</summary>
    public bool HasHostileEnemiesNearby() => encounters.HasHostileEnemiesNearby();

    /// <summary>Advances the full per-tick actor loop by <paramref name="elapsedMinutes"/> game minutes.</summary>
    public void StepTick(int elapsedMinutes) => tickRunner.StepTick(elapsedMinutes);

    /// <summary>Ticks the scheduled city guard arrival countdown, spawning guards on expiry.</summary>
    public void TickGuardCountdown() => crime.TickGuardCountdown();

    /// <summary>Spawns daytime street townsfolk when outdoor slots are inactive and no encounter or rest is active.</summary>
    public void TickTownsfolkReturn(bool isResting) => tickRunner.TickTownsfolkReturn(isResting);

    /// <summary>Clears the active street townsfolk slot count after a building wall trigger completes.</summary>
    public void ClearActivePeopleCount() => state.Counters.Slots.DosPeopleActiveCount = 0;

    /// <summary>Spawns <paramref name="count"/> hostile monsters or humanoid opponents near the player.</summary>
    public void SpawnCreaturePack(int creatureId, int count) => encounters.SpawnCreaturePack(creatureId, count);

    /// <summary>Spawns <paramref name="count"/> humanoid class opponents near the player.</summary>
    public int SpawnHumanoidEnemy(int creatureTypeId, int level, int count) =>
        encounters.SpawnHumanoidEnemy(creatureTypeId, level, count, false);

    /// <summary>Spawns <paramref name="count"/> humanoid class opponents with explicit sex override.</summary>
    public int SpawnHumanoidEnemy(int creatureTypeId, int level, int count, bool forceMale) =>
        encounters.SpawnHumanoidEnemy(creatureTypeId, level, count, forceMale);

    /// <summary>Alerts the city watch and spawns 2 city guards.</summary>
    public int AlertCityGuards() => crime.AlertCityGuards(2);

    /// <summary>Alerts the city watch and spawns <paramref name="count"/> city guards.</summary>
    public int AlertCityGuards(int count) => crime.AlertCityGuards(count);

    /// <summary>Schedules delayed city guard arrival after 15 ticks.</summary>
    public void ScheduleGuardArrival(bool isMurder) => crime.ScheduleGuardArrival(isMurder);

    /// <summary>Resolves a pickpocket attempt against <paramref name="npc"/>.</summary>
    public bool TryPickpocketNpc(EntMutIdx npc, out string message, out int stolenGold, out bool guardsAlerted) =>
        crime.TryPickpocketNpc(npc, out message, out stolenGold, out guardsAlerted);

    /// <summary>Resolves a world-view pickpocket attempt against <paramref name="npc"/> while preserving session RNG.</summary>
    public bool TryPickpocketTownsfolk(EntMutIdx npc) => crime.TryPickpocketTownsfolk(npc);

    /// <summary>Ends active combat alerts and clears active creature tracking across all live actors.</summary>
    public void CalmEveryone() => pool.CalmEveryone();

    /// <summary>Disposes all active actors and clears encounter counters before resting.</summary>
    public void ClearAllActorsForRest() => pool.ClearAllActorsForRest();

    /// <summary>Disposes all active actors on an in-place floor reload while keeping latched presence counts until the next tick.</summary>
    public void ClearActorsForInPlaceFloorChange() => pool.ClearActorsForInPlaceFloorChange();

    /// <summary>Rolls a rest-interruption ambush check and returns whether hostile enemies are nearby.</summary>
    public bool TryRollRestAmbush() => encounters.TryRollRestAmbush();

    /// <summary>Picks a 3-byte encounter group descriptor from the 14x85 encounter matrix.</summary>
    public EncounterEntry PickEncounterEntry(int level, int tableRow) =>
        encounters.PickEncounterEntry(level, tableRow, false);

    /// <summary>Triggers a scripted or quest encounter group.</summary>
    public bool StartQuestEncounter(byte count, byte creatureType, byte level) =>
        encounters.StartQuestEncounter(count, creatureType, level);

    /// <summary>Activates a marked dungeon creature flat when within active radius of the player.</summary>
    public bool ActivateFlatCreature(int flatWorldX, int flatWorldY, byte flatId, int creatureTypeId) =>
        encounters.ActivateFlatCreature(flatWorldX, flatWorldY, flatId, creatureTypeId);

    /// <summary>Returns the runtime race index (0..7) for humanoid actor <paramref name="ent"/>.</summary>
    public byte GetActorRaceIndex(EntMutIdx ent) => LevelActorRules.GetActorRaceIndex(ent);

    /// <summary>Returns the active fight outfit or rolled outfit equipment for humanoid <paramref name="ent"/>.</summary>
    public (bool Found, int ClassIdx, byte WeaponType, byte ArmorQuality, byte ShieldType, bool IsFemale, bool HasDrawnWeaponLayer)
        TryGetHumanoidOutfitInfo(EntMutIdx ent) => state.TryGetHumanoidOutfitInfo(ent);

    /// <summary>Reads the current AI attack, sight, and death-sound flags for <paramref name="ent"/>.</summary>
    public (bool IsAttacking, bool SeesPlayer, bool DeathSoundPlayed) GetActorCombatFlags(EntMutIdx ent) =>
        LevelActorRules.GetActorCombatFlags(ent);

    /// <summary>Restores checkpointed AI runtime flags onto <paramref name="ent"/>.</summary>
    public void RestoreActorCombatFlags(EntMutIdx ent, bool isAttacking, bool seesPlayer, bool deathSoundPlayed) =>
        pool.RestoreActorCombatFlags(ent, isAttacking, seesPlayer, deathSoundPlayed);

    /// <summary>Reads the original wall-plane flat source byte and tile key for <paramref name="ent"/>.</summary>
    public (byte FlatSourceByte, int FlatSourceTileKey) GetActorFlatSource(EntMutIdx ent) =>
        LevelActorRules.GetActorFlatSource(ent);

    /// <summary>Restores checkpointed wall-plane flat source metadata onto <paramref name="ent"/>.</summary>
    public void RestoreActorFlatSource(EntMutIdx ent, byte flatSourceByte, int flatSourceTileKey) =>
        pool.RestoreActorFlatSource(ent, flatSourceByte, flatSourceTileKey);

    /// <summary>Computes integer 0..511 heading from start to target world coordinates.</summary>
    public static int ComputeHeading(int fromX, int fromY, int toX, int toY) =>
        LevelCombatMath.ComputeHeading(fromX, fromY, toX, toY);
}
