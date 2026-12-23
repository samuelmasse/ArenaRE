namespace ArenaRE;

/// <summary>Pure travel-deadline calculation rules for Palace radiant quests and Person dungeon offers.</summary>
public static class PalaceQuestDeadlineRules
{
    /// <summary>Computes and writes the travel deadline for a Person-goal Palace dungeon offer.</summary>
    public static void ApplyDungeonOfferDeadline(
        ref PalaceQuestRecord rec,
        CityDataTable? cityData,
        ReadOnlySpan<byte> terrainRaw,
        ExeGameTables? tables,
        int currentProvince,
        Vec2i currentWorldPos,
        Vec2i dungeonPos,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        int playerClassIndex,
        byte playerLevel,
        string? dungeonName,
        bool fixOfferStage)
    {
        ushort days;

        if (cityData != null && tables.HasValue)
        {
            var route = WorldTravelRouteRules.ComputeExactTravelDays(
                cityData, terrainRaw, weatherByRegion, currentMinutes,
                currentProvince, currentWorldPos.X, currentWorldPos.Y,
                currentProvince, dungeonPos.X, dungeonPos.Y,
                (byte)playerClassIndex, playerLevel, tables.Value, false, false);
            days = route.Days;
        }
        else days = (ushort)MainQuestCatalog.ComputeTravelDays(currentWorldPos, dungeonPos, playerClassIndex, playerLevel);

        if (ShouldDoubleDungeonOfferDays(rec.Header.Stage, dungeonName, fixOfferStage))
            days = (ushort)(days + days);

        var totalDays = (ushort)(playerLevel + 1 + days);
        rec.Header.DeadlineMinutes = rec.Header.StartMinutes + QuestTableRules.DaysToMinutes(totalDays);
    }

    /// <summary>Computes and writes the exact overland travel deadline for a generated Palace quest.</summary>
    public static void SetExactPalaceQuestDeadline(
        ref PalaceQuestRecord rec,
        bool roundTrip,
        CityDataTable? cityData,
        ReadOnlySpan<byte> terrainRaw,
        ExeGameTables? tables,
        int currentProvince,
        Vec2i currentWorldPos,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        byte playerClassByte,
        byte playerLevel)
    {
        var days = ComputeTravelDaysToPlace(
            cityData, terrainRaw, tables, currentProvince, currentWorldPos,
            rec.Endpoints.TargetLocationId, currentMinutes, weatherByRegion, playerClassByte, playerLevel);

        if (roundTrip)
            days = (ushort)(days + days);

        var totalDays = (ushort)(days + playerLevel + 1);
        rec.Header.DeadlineMinutes = rec.Header.StartMinutes + QuestTableRules.DaysToMinutes(totalDays);
    }

    private static ushort ComputeTravelDaysToPlace(
        CityDataTable? cityData,
        ReadOnlySpan<byte> terrainRaw,
        ExeGameTables? tables,
        int currentProvince,
        Vec2i currentWorldPos,
        byte targetLocationId,
        uint currentMinutes,
        ReadOnlySpan<byte> weatherByRegion,
        byte playerClassByte,
        byte playerLevel)
    {
        if (cityData == null || !tables.HasValue)
            return QuestMapRules.TravelDaysToPlace(cityData, currentWorldPos, targetLocationId, playerClassByte, playerLevel);

        var targetProvince = Math.Clamp(targetLocationId >> 5, 0, cityData.Provinces.Count - 1);
        var entryIndex = targetLocationId & 0x0F;
        var locations = cityData.Provinces[targetProvince].Locations;

        if ((uint)entryIndex >= (uint)locations.Count)
            return 1;

        var destPos = locations[entryIndex].Position;
        var route = WorldTravelRouteRules.ComputeExactTravelDays(
            cityData, terrainRaw, weatherByRegion, currentMinutes,
            currentProvince, currentWorldPos.X, currentWorldPos.Y,
            currentProvince, destPos.X, destPos.Y,
            playerClassByte, playerLevel, tables.Value, false, false);
        return route.Days;
    }

    private static bool ShouldDoubleDungeonOfferDays(QuestStage actualStage, string? dungeonName, bool fixOfferStage)
    {
        if (fixOfferStage)
            return actualStage != QuestStage.Guard;

        var observedStage = dungeonName != null && dungeonName.Length > 5 ? ((byte)dungeonName[5] & 0x0E) >> 1 : 0;
        return observedStage != (int)QuestStage.Guard;
    }
}
