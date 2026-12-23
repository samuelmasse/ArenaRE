namespace ArenaRE;

/// <summary>Evaluates hostile proximity, random encounter odds, quest ambushes, Jagar Tharn warnings, and city guards.</summary>
[Level]
public class LevelEncounterRoller(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelActorBag actors,
    LevelAiState aiState,
    LevelClockRestState state)
{
    private const ushort AmbushRowStride = 0x0045;
    private const ushort AmbushEntryStride = 3;
    private const int EncounterMaxCappedLevel = 20;

    /// <summary>Returns whether any live hostile creature or hostile NPC actor is currently active in the level.</summary>
    public bool HasHostileEnemiesNearby()
    {
        if (aiState.Counters.LatchedNearCreatureCount > 0)
            return true;

        var ents = actors.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) != 0 || (ent.Flags & LevelEntFlags.Surrendered) != 0)
                continue;

            if ((ent.Flags & LevelEntFlags.Hostile) != 0 || ent.Kind == LevelEntKind.Creature)
                return true;
        }

        return false;
    }

    /// <summary>Returns whether per-minute random encounters may roll in the current area.</summary>
    public bool IsPerMinuteEncounterAllowed()
    {
        var areaKind = session.Geography.Location.AreaKind;

        if (areaKind == ArenaAreaKind.City)
            return true;

        var isOutdoors = (session.State.Save.Meta.SavedMapFlags & 0b0000_0000_0000_0100) != 0
            || areaKind == ArenaAreaKind.Wilderness;
        return !isOutdoors && (areaKind == ArenaAreaKind.Interior || !state.IsResting);
    }

    /// <summary>Evaluates area/time/holiday random encounter odds and selects an encounter group from the matrix.</summary>
    public bool CheckRandomEncounter(out RolledEncounterInfo? encounter)
    {
        encounter = null;

        if (!content.IsLoaded
            || (session.State.Flags.PendingFlags & LevelClockRules.PendingFlagQuestScene) != 0
            || HasHostileEnemiesNearby()
            || IsInBuildingSquare()
            || (!state.IsResting && HasActiveTownsfolk()))
        {
            return false;
        }

        var geo = session.Geography;
        var (chance, baseRow, effectiveNight) = LevelClockRules.ComputeEncounterOdds(
            geo.Location.AreaKind,
            geo.Place.BuildingKind,
            geo.Place.IsBrokenIn,
            geo.Weather.ClimateCode,
            state.IsResting,
            session.Clock.IsNight,
            content.Catalog.Tables.Encounters.EncounterChances);

        if (chance != 0 && session.Clock.IsNight && session.Clock.IsHolidayNightEncounterDay)
            chance = WorldClock.HolidayNightEncounterChance;

        if (chance == 0 || (byte)(session.Rng.Next() % 100u) >= (byte)chance)
            return false;

        var tableRow = baseRow + (effectiveNight ? 7 : 0);
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~LevelClockRules.GameFlagClearOnEncounter);

        if (tableRow > LevelClockRules.MaxEncounterRow)
            return false;

        if ((session.State.Flags.GameFlags & LevelClockRules.GameFlagMainQuestEncounter) != 0
            && session.Quests.StaffPiecesCollected > 0)
        {
            var jagarTextId = 0x0570 + session.Quests.StaffPiecesCollected - 1;
            encounter = new(tableRow, -1, 0, 0, 0, false, 0, jagarTextId);
            return true;
        }

        encounter = PickEncounterEntry(session.Player.Identity.Level, tableRow);
        return encounter.HasValue;
    }

    /// <summary>Completes a deferred Main Quest encounter roll after Jagar Tharn's warning video finishes.</summary>
    public RolledEncounterInfo? CompleteDeferredJagarEncounter(int tableRow)
    {
        if (!content.IsLoaded || tableRow < 0 || tableRow > LevelClockRules.MaxEncounterRow)
            return null;

        return PickEncounterEntry(session.Player.Identity.Level, tableRow);
    }

    /// <summary>Decrements the quest ambush countdown and rolls a quest ambush when an active sidequest allows one.</summary>
    public bool CheckQuestAmbush(out RolledEncounterInfo? ambush) => CheckQuestAmbush(null, out ambush);

    /// <summary>Decrements the quest ambush countdown, invoking <paramref name="onAmbushTriggered"/> before re-rolling delay.</summary>
    public bool CheckQuestAmbush(Action<RolledEncounterInfo>? onAmbushTriggered, out RolledEncounterInfo? ambush)
    {
        ambush = null;

        if (!content.IsLoaded || !CanRollQuestAmbush(out var ambushRow))
            return false;

        var nextCountdown = (byte)(session.Quests.Runtime.AmbushCountdown - 1);
        session.Quests.Runtime.AmbushCountdown = nextCountdown;

        if (nextCountdown != 0)
            return false;

        var geo = session.Geography;
        var nightFlag = session.Clock.IsNight;
        var roll = (byte)(session.Rng.Next() % 100u);
        var chanceIndex = state.IsResting ? 1 : 0;

        if (!geo.Place.IsBrokenIn
            && (geo.Place.BuildingKind != WorldGeography.BuildingKindTavern
                || geo.Location.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness))
        {
            chanceIndex = 2;
            nightFlag = true;
        }

        var questsCat = content.Catalog.Tables.Domains.WorldDomain.Quests;

        if (roll <= questsCat.Rolls.AmbushChanceTable[chanceIndex])
            ambush = RollAmbushEntry(questsCat, ambushRow, nightFlag);

        if (ambush.HasValue)
            onAmbushTriggered?.Invoke(ambush.Value);

        session.Quests.Runtime.AmbushCountdown = (byte)session.Rng.Range(
            LevelClockRules.AmbushCountdownMin, LevelClockRules.AmbushCountdownMaxExclusive);
        return ambush.HasValue;
    }

    /// <summary>Builds a city guard encounter scaled to the active settlement kind.</summary>
    public RolledEncounterInfo BuildCityGuardEncounter()
    {
        byte guardLevel = 1;

        if (content.IsLoaded)
        {
            var combat = content.Catalog.Tables.Combat;
            var settlement = Math.Clamp(session.Geography.Location.LocationKind, 0, Math.Max(0, combat.GuardBaseLevels.Length - 1));

            if (combat.GuardBaseLevels.Length > 0)
                guardLevel = combat.GuardBaseLevels[settlement];
        }

        return new(-1, -1, 1, 41, guardLevel, false, 0, 0);
    }

    private bool CanRollQuestAmbush(out int ambushRow)
    {
        ambushRow = 0;

        if ((session.State.Flags.PendingFlags & LevelClockRules.PendingFlagQuestScene) != 0
            || HasActiveTownsfolk()
            || HasHostileEnemiesNearby()
            || IsInBuildingSquare())
        {
            return false;
        }

        var geo = session.Geography;

        if (geo.Location.AreaKind == ArenaAreaKind.Interior
            && !geo.Place.IsBrokenIn
            && geo.Place.BuildingKind != WorldGeography.BuildingKindTavern
            && geo.Place.BuildingKind < WorldGeography.BuildingKindCrypt)
        {
            return false;
        }

        var quests = session.Quests.Slots.PalaceQuests;

        for (var i = 0; i < quests.Length; i++)
        {
            ref readonly var rec = ref quests[i];

            if (rec.Header.Kind != QuestKind.Active)
                continue;

            if (rec.Header.Stage == QuestStage.Guard)
                return false;

            ambushRow = rec.Endpoints.PlaceKind;
            return true;
        }

        return false;
    }

    private RolledEncounterInfo? RollAmbushEntry(QuestCatalog questsCat, int ambushRow, bool nightFlag)
    {
        var d4 = session.Rng.RollExclusive(4);
        var clampedLevel = Math.Min(session.Player.Identity.Level, LevelClockRules.AmbushMaxLevel);
        var entryOffset = (ushort)(((clampedLevel + d4) * AmbushEntryStride) + (ambushRow * AmbushRowStride));

        var creatureType = questsCat.Misc.AmbushTable[entryOffset];
        var creatureCount = questsCat.Misc.AmbushTable[entryOffset + 1];
        var creatureLevel = questsCat.Misc.AmbushTable[entryOffset + 2];

        if ((!nightFlag && IsCreatureBlockedInDaytime(creatureType)) || creatureType == 0 || creatureCount == 0)
            return null;

        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~LevelClockRules.GameFlagClearOnEncounter);
        state.IsResting = false;
        return new(-1, -1, creatureCount, creatureType, creatureLevel, true, ambushRow + LevelClockRules.AmbushTextBase, 0);
    }

    private RolledEncounterInfo? PickEncounterEntry(int level, int tableRow)
    {
        var encTables = content.Catalog.Tables.Encounters;
        var matrix = encTables.EncounterLevelMatrix;
        var entries = encTables.EncounterEntries;

        if ((uint)tableRow >= EncounterTables.MatrixRows || entries.Length == 0)
            return null;

        var effectiveLevel = level;
        var mainQuestEncounter = false;

        if ((session.State.Flags.GameFlags & LevelClockRules.GameFlagMainQuestEncounter) != 0)
        {
            mainQuestEncounter = true;
            session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~LevelClockRules.GameFlagMainQuestEncounter);
            effectiveLevel = (byte)(session.Quests.StaffPiecesCollected + session.Player.Identity.Level);
        }

        var targetLevel = RollEncounterTargetLevel(effectiveLevel, mainQuestEncounter);
        var pickedIdx = PickMatrixSlot(matrix, tableRow, targetLevel);

        if ((uint)pickedIdx >= (uint)entries.Length)
            return null;

        var jagarWarning = mainQuestEncounter && session.Quests.StaffPiecesCollected > 0
            ? 0x0570 + session.Quests.StaffPiecesCollected - 1
            : 0;
        var entry = entries[pickedIdx];
        return new(tableRow, pickedIdx, entry.Count, entry.CreatureType, entry.Level, false, 0, jagarWarning);
    }

    private byte RollEncounterTargetLevel(int effectiveLevel, bool mainQuestEncounter)
    {
        var cappedLevel = Math.Min(effectiveLevel + 1, EncounterMaxCappedLevel);
        var bound = session.Rng.RollExclusive(4) + cappedLevel;
        var chosen = 0;

        for (var guard = 0; guard < 128; guard++)
        {
            var rolled = session.Rng.RollCappedDice(bound << 1);
            chosen = rolled > bound ? bound - (rolled - bound) : rolled;
            var half = bound >> 1;

            if (chosen >= half)
                break;

            bound = half + half;
        }

        if (chosen == 0)
            chosen = 1;

        var playerLevel = session.Player.Identity.Level;

        if (playerLevel == 0 && chosen >= 2)
            chosen = session.Rng.RollExclusive(3);

        if (mainQuestEncounter && (byte)(chosen & 0xFF) < playerLevel)
            chosen = (byte)(playerLevel - session.Rng.RollExclusive(3));

        return (byte)(chosen & 0xFF);
    }

    private int PickMatrixSlot(byte[] matrix, int tableRow, byte targetLevel)
    {
        var rowBase = tableRow * EncounterTables.MatrixCols;
        Span<int> matched = stackalloc int[2];
        var matchedCount = 0;

        for (var idx = 0; idx < EncounterTables.MatrixCols && rowBase + idx < matrix.Length; idx++)
        {
            if (matrix[rowBase + idx] != targetLevel)
                continue;

            matched[matchedCount++] = idx;

            if (matchedCount == 2)
                break;
        }

        if (matchedCount == 0)
            return -1;

        var pickSlot = (session.Rng.Next() & 1u) != 0 && matchedCount > 1 ? 1 : 0;
        return matched[pickSlot];
    }

    private bool IsInBuildingSquare()
    {
        var wallWord = grid.GetWall(motor.TileX, motor.TileY);
        var lo = (byte)(wallWord & 0xFF);
        var hi = (byte)(wallWord >> 8);
        return (short)wallWord > 0 && hi != lo;
    }

    private bool HasActiveTownsfolk()
    {
        var ents = actors.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive && ent.Kind == LevelEntKind.Townsfolk && (ent.Flags & LevelEntFlags.Dead) == 0)
                return true;
        }

        return false;
    }

    private bool IsCreatureBlockedInDaytime(byte creatureType)
    {
        var table = content.Catalog.Tables.Domains.WorldDomain.Quests.Rolls.DayExcludedCreatures;

        for (var i = 0; i < table.Length; i++)
        {
            if (table[i] == 0)
                return false;

            if (table[i] == creatureType)
                return true;
        }

        return false;
    }
}
