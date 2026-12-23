namespace ArenaRE;

/// <summary>Generates per-city Palace radiant quest offers and Tavern errand offers upon entering a settlement.</summary>
[World]
public class WorldCityQuestGenerator(
    WorldSession session,
    WorldCityQuestDirectory directory,
    WorldPalaceQuestGenerator palaceGenerator,
    WorldTavernErrands tavernErrands,
    WorldQuestTalkQueue talkQueue)
{
    private const int ImperialProvinceIndex = 8;
    private const ushort PendingFlagJustLoaded = 0x4000;
    private const int PalaceQuestRollDivisor = 20;

    /// <summary>Populates offered Palace or Tavern quests and binds active Palace quest goals for the current settlement.</summary>
    public void GeneratePlaceQuests()
    {
        GenerateNewPlaceQuests();
        BindActivePalaceQuestGoalsForCurrentCity();
    }

    private void GenerateNewPlaceQuests()
    {
        if ((session.State.Flags.PendingFlags & PendingFlagJustLoaded) != 0)
            return;

        var placeDay = (ushort)session.Clock.SkyDay;

        if (placeDay == session.Quests.Slots.LastQuestPlaceDay)
            return;

        talkQueue.ClearPlaceQuests(session.Clock.TotalMinutes, false);
        session.Quests.Slots.LastQuestPlaceDay = placeDay;

        var savedSeed = session.Rng.Seed;
        var ticks = session.Clock.BiosTicks;
        session.Rng.Seed = ticks;
        RollNewPlaceQuests(ticks);
        session.Rng.Seed = savedSeed;
    }

    private void RollNewPlaceQuests(uint ticks)
    {
        if (session.Geography.Location.ProvinceIndex == ImperialProvinceIndex)
            return;

        var questRoll = (byte)(session.Rng.Range(0, PalaceQuestRollDivisor) & 0xFF);
        var playerLevel = (byte)session.Player.Identity.Level;
        var dir = directory.ResolveCityBuildingDirectory();

        if (questRoll < playerLevel && TryGenerateCityPalaceQuest(dir, playerLevel, ticks))
            return;

        GenerateCityTavernErrands(dir, playerLevel, ticks);
    }

    private void BindActivePalaceQuestGoalsForCurrentCity()
    {
        var palaceQuests = session.Quests.Slots.PalaceQuests;
        var placeByte = (byte)(session.Geography.Location.LocationId & 0xFF);
        CityBuildingDirectory? cachedDir = null;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind != QuestKind.Active || rec.Endpoints.TargetLocationId != placeByte)
                continue;

            var dir = cachedDir ?? (cachedDir = directory.ResolveCityBuildingDirectory()).Value;

            switch (rec.Header.GoalKind)
            {
                case QuestGoalKind.Tavern:
                    BindCityBuildingGoal(ref rec, dir.Taverns);
                    break;
                case QuestGoalKind.EquipmentStore:
                    BindCityBuildingGoal(ref rec, dir.Stores);
                    break;
                case QuestGoalKind.Temple:
                    BindCityBuildingGoal(ref rec, dir.Temples);
                    break;
                case QuestGoalKind.Palace:
                    rec.Endpoints.Goal = (rec.Endpoints.Goal & 0xFFFF_0000u) | dir.PalaceSquare;
                    break;
                case QuestGoalKind.None:
                    rec.Endpoints.Goal = (rec.Endpoints.Goal & 0xFFFF_0000u) | PalaceQuestRecord.PalaceGiverId;
                    break;
            }
        }
    }

    private static void BindCityBuildingGoal(ref PalaceQuestRecord rec, IReadOnlyList<uint> list)
    {
        if (list.Count == 0)
            return;

        var wantedPair = (ushort)(rec.Endpoints.Goal >> 16);

        for (var i = 0; i < list.Count; i++)
        {
            if ((ushort)(list[i] >> 16) == wantedPair)
            {
                rec.Endpoints.Goal = (rec.Endpoints.Goal & 0xFFFF_0000u) | (list[i] & 0xFFFFu);
                return;
            }
        }

        rec.Endpoints.Goal = list[0];
    }

    private bool TryGenerateCityPalaceQuest(CityBuildingDirectory dir, byte playerLevel, uint ticks)
    {
        if (session.Quests.Slots.FindFreePalaceQuestSlot() < 0)
            return false;

        var geo = session.Geography;
        var locSeed = geo.Place.LocationNameSeed != 0u ? geo.Place.LocationNameSeed : geo.Location.LocationSeed;
        return palaceGenerator.TryGeneratePalaceQuest(
            geo.Location.ProvinceIndex,
            (byte)geo.Location.LocationId,
            locSeed,
            geo.Location.LocationKind,
            session.Clock.TotalMinutes,
            geo.Weather.WeatherByRegion,
            playerLevel,
            session.Player.Identity.ClassIndex,
            session.ActiveCityData,
            targetId => directory.BuildTargetCityBuildingDirectory(dir, targetId),
            ticks,
            out _);
    }

    private void GenerateCityTavernErrands(CityBuildingDirectory dir, byte playerLevel, uint ticks)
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

        var locId = (byte)session.Geography.Location.LocationId;

        for (var iter = 0; iter < quota; iter++)
        {
            if (session.Quests.Slots.FindFreeTavernErrandSlot() < 0)
                break;

            if (!tavernErrands.TryGenerateTavernErrand(locId, session.Clock.TotalMinutes, playerLevel, dir, out var slotIdx))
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
