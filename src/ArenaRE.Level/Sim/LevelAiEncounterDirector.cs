namespace ArenaRE;

/// <summary>Directs random, rest-ambush, quest, and map-flat creature encounters using the 14x85 encounter matrix.</summary>
[Level]
public class LevelAiEncounterDirector(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelAiState state,
    LevelAiSlotPool pool,
    LevelAiMonsterSpawner monsterSpawner,
    LevelAiHumanoidSpawner humanoidSpawner)
{
    private const ushort FlagMainQuestEncounterPending = 0b1000_0000_0000_0000;

    /// <summary>Gets or sets whether the next random encounter triggers a main-quest Jagar Tharn warning.</summary>
    public bool MainQuestEncounterPending
    {
        get => (session.State.Flags.GameFlags & FlagMainQuestEncounterPending) != 0;
        set
        {
            if (value)
                session.State.Flags.GameFlags |= FlagMainQuestEncounterPending;
            else
                session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~FlagMainQuestEncounterPending);
        }
    }

    /// <summary>Returns whether any living hostile creature is within active radius of the player camera.</summary>
    public bool HasHostileEnemiesNearby() => pool.HasHostileEnemiesNearby(motor.CameraPosition);

    /// <summary>Spawns <paramref name="count"/> hostile monsters or humanoid opponents near the player.</summary>
    public void SpawnCreaturePack(int creatureId, int count)
    {
        if (count <= 0)
            return;

        if (ArenaCreatureCatalog.IsHumanoidCreatureType(creatureId))
            humanoidSpawner.SpawnHumanoidEnemy(creatureId, Math.Max(0, session.Player.Identity.Level), count, false, out _);
        else
            monsterSpawner.SpawnMonsters(creatureId, count);
    }

    /// <summary>Spawns <paramref name="count"/> humanoid class opponents near the player.</summary>
    public int SpawnHumanoidEnemy(int creatureTypeId, int level, int count, bool forceMale) =>
        humanoidSpawner.SpawnHumanoidEnemy(creatureTypeId, level, count, forceMale, out _);

    /// <summary>Triggers a scripted or quest encounter group.</summary>
    public bool StartQuestEncounter(byte count, byte creatureType, byte level) =>
        !state.EncounterLocked && BringEncounter(new(count, creatureType, level));

    /// <summary>Activates a marked dungeon creature flat when within active radius of the player.</summary>
    public bool ActivateFlatCreature(int flatWorldX, int flatWorldY, byte flatId, int creatureTypeId)
    {
        if (state.Counters.DosCreaturesActiveCount == 0
            || (session.State.Flags.GameFlags & LevelClockRules.GameFlagClearOnEncounter) == 0)
        {
            session.State.Carryover.FlatCreatureNumber = flatId;
        }

        if ((session.State.Flags.PendingFlags & QuestRules.PendingFlagQuestFlatPlaced) != 0)
            session.State.Flags.PendingFlags |= LevelClockRules.PendingFlagQuestScene;

        var dist = LevelAiRules.ApproxDist(new(flatWorldX, flatWorldY, 0), motor.CameraPosition);

        if (dist >= LevelAiRules.CreatureActiveRadius)
            return false;

        if (grid.Meta.AreaKind != ArenaAreaKind.City && grid.Meta.AreaKind != ArenaAreaKind.Interior)
            session.State.Flags.PendingFlags |= LevelCombatRules.PendingFlagQuestTarget;

        session.State.Flags.GameFlags |= LevelClockRules.GameFlagClearOnEncounter;

        if (pool.CountFreeCreatureSlots() <= 0)
            return false;

        var activeType = pool.GetActiveEncounterType();

        if (activeType != 0 && activeType != creatureTypeId)
            return false;

        EntMutIdx spawnedEnt;

        if (ArenaCreatureCatalog.IsHumanoidCreatureType(creatureTypeId))
        {
            var isHandCraftedDungeon = grid.Meta.AreaKind == ArenaAreaKind.StartDungeon
                || (grid.Meta.AreaKind == ArenaAreaKind.Dungeon
                    && !DungeonLocationRules.IsProceduralDungeonMarker(session.Geography.Location.ActiveMifName)
                    && content.Archive.Contains(session.Geography.Location.ActiveMifName));
            var forceMale = !isHandCraftedDungeon && grid.Meta.AreaKind != ArenaAreaKind.Interior;
            var spawned = humanoidSpawner.SpawnHumanoidEnemy(
                creatureTypeId, session.Player.Identity.Level, 1, forceMale, out spawnedEnt);

            if (spawned <= 0 || spawnedEnt == default)
                return false;
        }
        else
        {
            spawnedEnt = monsterSpawner.SpawnSingleMonster(creatureTypeId, flatWorldX, flatWorldY, true);

            if (spawnedEnt == default)
                return false;
        }

        monsterSpawner.FinalizeFlatCreatureActivation(spawnedEnt, flatWorldX, flatWorldY, flatId);
        return true;
    }

    /// <summary>Rolls a rest-interruption ambush check and returns whether hostile enemies are nearby.</summary>
    public bool TryRollRestAmbush()
    {
        if (pool.HasHostileEnemiesNearby(motor.CameraPosition))
            return true;

        TryTriggerRandomEncounter(true);
        return pool.HasHostileEnemiesNearby(motor.CameraPosition);
    }

    /// <summary>Evaluates per-minute random encounter spawning when the active area permits encounters.</summary>
    public void StepRandomEncounterMinute()
    {
        var allow = grid.Meta.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.StartDungeon or ArenaAreaKind.Wilderness
            || (grid.Meta.AreaKind == ArenaAreaKind.City && session.Clock.IsNight)
            || (grid.Meta.AreaKind == ArenaAreaKind.Interior
                && (session.Geography.Place.IsBrokenIn
                    || session.Geography.Place.BuildingKind >= WorldGeography.BuildingKindCrypt));

        if (allow)
            TryTriggerRandomEncounter(false);
    }

    /// <summary>Computes encounter percentage chance and base table row for the current area and time.</summary>
    public EncounterOddsInfo ComputeEncounterOdds(bool isNight, bool isResting)
    {
        var tableRow = 7;
        var idx = (int)grid.Meta.AreaKind;
        var nextNight = isNight;
        state.LastNightFlag = isNight;

        if (grid.Meta.AreaKind == ArenaAreaKind.Interior)
        {
            var interiorOdds = ComputeInteriorEncounterOdds(isResting, ref idx, ref tableRow, ref nextNight);

            if (interiorOdds.HasValue)
                return interiorOdds.Value;
        }

        if (idx >= 2)
        {
            nextNight = false;

            if (isResting)
                idx += 5;

            return MakeOdds(idx, nextNight, tableRow);
        }

        tableRow = idx == 1 ? Math.Clamp((int)session.Geography.Weather.ClimateCode, 0, 6) : 6;

        if (idx != 1)
            nextNight = false;

        if (state.LastNightFlag)
            idx += 5;

        return MakeOdds(idx, nextNight, tableRow);
    }

    /// <summary>Picks a 3-byte encounter group descriptor from the 14x85 encounter matrix.</summary>
    public EncounterEntry PickEncounterEntry(int level, int tableRow, bool isMainQuestBoost)
    {
        var rng = session.Rng;
        var enc = content.Catalog.Tables.Encounters;
        var clampedRow = Math.Clamp(tableRow, 0, EncounterTables.MatrixRows - 1);
        var cappedLevel = Math.Min(Math.Max(0, level) + 1, LevelAiRules.EncounterMaxCappedLevel);
        var chosen = RollEncounterTargetLevel(rng, cappedLevel, isMainQuestBoost);
        var targetLevel = (byte)(chosen & 0xFF);
        var rowBase = clampedRow * EncounterTables.MatrixCols;
        var slot0 = 0;
        var slot1 = 0;
        var matched = 0;

        for (var col = 0; col < EncounterTables.MatrixCols; col++)
        {
            if (enc.EncounterLevelMatrix[rowBase + col] != targetLevel)
                continue;

            if (matched == 0)
                slot0 = col;
            else slot1 = col;

            if (++matched == 2)
                break;
        }

        if (matched == 1)
            slot1 = slot0;

        var pickedIdx = (rng.Next() & 1) != 0 ? slot1 : slot0;
        return enc.EncounterEntries[Math.Clamp(pickedIdx, 0, enc.EncounterEntries.Length - 1)];
    }

    private bool TryTriggerRandomEncounter(bool isResting)
    {
        if (state.EncounterLocked || pool.HasHostileEnemiesNearby(motor.CameraPosition) || IsPlayerInBuildingSquare())
            return false;

        var isNight = session.Clock.IsNight;
        var odds = ComputeEncounterOdds(isNight, isResting);

        if (odds.Chance > 0 && isNight
            && session.Clock.DayOfYear is LevelAiRules.HolidayDayFirst or LevelAiRules.HolidayDaySecond)
        {
            odds = odds with { Chance = LevelAiRules.HolidayNightEncounterChance };
        }

        if (odds.Chance <= 0 || session.Rng.Next() % 100 >= odds.Chance)
            return false;

        var tableRow = odds.TableRow + (state.LastNightFlag ? 7 : 0);
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~LevelClockRules.GameFlagClearOnEncounter);
        return tableRow <= LevelAiRules.MaxEncounterRow && TriggerEncounter(tableRow);
    }

    private bool TriggerEncounter(int tableRow)
    {
        var level = session.Player.Identity.Level;
        var isMainQuest = false;

        if (MainQuestEncounterPending)
        {
            var pieces = session.Quests.StaffPiecesCollected;

            if (pieces > 0)
            {
                state.LastJagarWarningTextId = LevelAiRules.JagarBaseTextId + pieces - 1;
                isMainQuest = true;
                MainQuestEncounterPending = false;
                level = Math.Min(255, pieces + session.Player.Identity.Level);
            }
        }

        var entry = PickEncounterEntry(level, tableRow, isMainQuest);
        return BringEncounter(entry);
    }

    private bool BringEncounter(EncounterEntry entry)
    {
        var activeType = pool.GetActiveEncounterType();

        if (activeType != 0 && activeType != entry.CreatureType)
            return false;

        var freeSlots = pool.CountFreeCreatureSlots();

        if (freeSlots <= 0 || entry.Count == 0)
            return false;

        var count = Math.Min((int)entry.Count, freeSlots);
        return ArenaCreatureCatalog.IsHumanoidCreatureType(entry.CreatureType)
            ? humanoidSpawner.SpawnHumanoidEnemy(entry.CreatureType, entry.Level, count, false, out _) > 0
            : monsterSpawner.SpawnMonsters(entry.CreatureType, count) > 0;
    }

    private EncounterOddsInfo? ComputeInteriorEncounterOdds(
        bool isResting, ref int idx, ref int tableRow, ref bool nextNight)
    {
        var bldg = session.Geography.Place.BuildingKind;

        if (bldg < WorldGeography.BuildingKindCrypt)
        {
            if (!session.Geography.Place.IsBrokenIn)
                return new(0, tableRow, nextNight);

            if (bldg != WorldGeography.BuildingKindMagesGuild)
            {
                tableRow = 6;
                nextNight = false;
            }

            state.LastNightFlag = false;
            return new(20, tableRow, nextNight);
        }

        if (bldg == WorldGeography.BuildingKindCrypt)
        {
            state.LastNightFlag = true;
            return isResting ? MakeOdds(7, false, tableRow) : new(0, tableRow, false);
        }

        idx = 3;
        return null;
    }

    private int RollEncounterTargetLevel(ArenaRng rng, int cappedLevel, bool isMainQuestBoost)
    {
        var bound = rng.RollExclusive(4) + cappedLevel;
        var chosen = Math.Max(1, cappedLevel);

        for (var guard = 0; guard < 1024; guard++)
        {
            var rolled = LevelAiRules.RollFoldedDice(rng, bound, bound);
            var half = bound >> 1;

            if (rolled >= half)
            {
                chosen = rolled;
                break;
            }

            bound = half + half;
        }

        if (chosen == 0)
            chosen = 1;

        var playerLevel = (byte)Math.Clamp(session.Player.Identity.Level, 0, 255);

        if (playerLevel == 0 && chosen >= 2)
            chosen = rng.RollExclusive(3);

        if (isMainQuestBoost && (byte)(chosen & 0xFF) < playerLevel)
        {
            var negDelta = (ushort)(0 - rng.RollExclusive(3));
            var lowByte = (byte)((negDelta & 0xFF) + playerLevel);
            chosen = (negDelta & 0xFF00) | lowByte;
        }

        return chosen;
    }

    private EncounterOddsInfo MakeOdds(int slotIdx, bool storedNight, int row)
    {
        var table = content.Catalog.Tables.Encounters.EncounterChances;
        var chance = (uint)slotIdx < (uint)table.Length ? table[slotIdx] : 0;
        state.LastNightFlag = storedNight;
        return new(chance, row, storedNight);
    }

    private bool IsPlayerInBuildingSquare()
    {
        var wall = grid.GetWall(motor.TileX, motor.TileY);
        return (short)wall > 0 && (wall >> 8) != (wall & 0xFF);
    }
}
