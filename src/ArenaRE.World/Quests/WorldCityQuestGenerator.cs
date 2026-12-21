namespace ArenaRE;

/// <summary>Generates per-city Palace radiant quest offers and Tavern errand offers upon entering a settlement.</summary>
public static class WorldCityQuestGenerator
{
    private const int ImperialProvinceIndex = 8;
    private const ushort PendingFlagJustLoaded = 0x4000;
    private const int PalaceQuestRollDivisor = 20;

    /// <summary>Populates offered Palace or Tavern quests for the current settlement while preserving <see cref="WorldSession.Rng"/>.</summary>
    public static void GeneratePlaceQuests(WorldSession session, AppArenaContent content)
    {
        if ((session.State.Flags.PendingFlags & PendingFlagJustLoaded) != 0)
            return;

        var placeDay = (ushort)session.Clock.SkyDay;

        if (placeDay == session.Quests.Slots.LastQuestPlaceDay)
            return;

        ClearInactivePlaceQuests(session, content);
        session.Quests.Slots.LastQuestPlaceDay = placeDay;

        var savedSeed = session.Rng.Seed;
        var ticks = session.Clock.BiosTicks;

        try
        {
            session.Rng.Seed = ticks;

            if (session.Geography.Location.ProvinceIndex == ImperialProvinceIndex)
                return;

            var questRoll = (byte)(session.Rng.Range(0, PalaceQuestRollDivisor) & 0xFF);
            var playerLevel = (byte)session.Player.Identity.Level;
            var dir = session.Geography.BuildCityBuildingDirectory();
            var rolls = new WorldQuestRolls(content, session.Rng, session.Quests);

            if (questRoll < playerLevel && TryGenerateCityPalaceQuest(session, content, rolls, dir, playerLevel, ticks))
                return;

            GenerateCityTavernErrands(session, rolls, dir, playerLevel, ticks);
        }
        finally
        {
            session.Rng.Seed = savedSeed;
        }
    }

    private static void ClearInactivePlaceQuests(WorldSession session, AppArenaContent content)
    {
        var deadlines = new WorldQuestDeadlines(content, session.Rng, session.Quests);
        var talkQueue = new WorldQuestTalkQueue(session.Quests, deadlines);
        talkQueue.ClearPlaceQuests(session.Clock.TotalMinutes, false);
    }

    private static bool TryGenerateCityPalaceQuest(
        WorldSession session,
        AppArenaContent content,
        WorldQuestRolls rolls,
        CityBuildingDirectory dir,
        byte playerLevel,
        uint ticks)
    {
        if (session.Quests.Slots.FindFreePalaceQuestSlot() < 0)
            return false;

        var geo = session.Geography;
        var generator = new WorldPalaceQuestGenerator(content, session.Rng, session.Quests, rolls);
        var locSeed = geo.Place.LocationNameSeed != 0u ? geo.Place.LocationNameSeed : geo.Location.LocationSeed;
        return generator.TryGeneratePalaceQuest(
            geo.Location.ProvinceIndex,
            (byte)geo.Location.LocationId,
            locSeed,
            geo.Location.LocationKind,
            session.Clock.TotalMinutes,
            playerLevel,
            session.Player.Identity.ClassIndex,
            session.ActiveCityData,
            _ => dir,
            ticks,
            out _);
    }

    private static void GenerateCityTavernErrands(
        WorldSession session,
        WorldQuestRolls rolls,
        CityBuildingDirectory dir,
        byte playerLevel,
        uint ticks)
    {
        var tavernCount = dir.Taverns.Count;
        var quota = QuestRules.QuestSlotCount;

        if (tavernCount < QuestRules.QuestSlotCount)
        {
            var occupied = CountOccupiedErrandSlots(session.Quests.Slots.TavernErrands);
            quota = tavernCount - occupied;

            if (quota <= 0)
                return;
        }

        var errands = new WorldTavernErrands(session.Rng, session.Quests, rolls);
        var locId = (byte)session.Geography.Location.LocationId;

        for (var iter = 0; iter < quota; iter++)
        {
            if (session.Quests.Slots.FindFreeTavernErrandSlot() < 0)
                break;

            if (!errands.TryGenerateTavernErrand(locId, session.Clock.TotalMinutes, playerLevel, dir, out var slotIdx))
                break;

            session.Quests.Slots.TavernErrands[slotIdx].Header.Word0 = ticks;
        }
    }

    private static int CountOccupiedErrandSlots(TavernErrandRecord[] errands)
    {
        var count = 0;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (errands[i].Header.Kind is QuestKind.Offered or QuestKind.Active)
                count++;
        }

        return count;
    }
}
