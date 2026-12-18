namespace ArenaRE;

/// <summary>Matches the active Main Quest stage contact against the player's current building.</summary>
[World]
public class WorldBuildingQuestContact(
    AppArenaContent content,
    WorldGeography geography,
    WorldQuests quests)
{
    /// <summary>Checks whether the current Main Quest stage contact resides in the specified building.</summary>
    public MainQuestBuildingContact CheckContactInBuilding(int buildingKind, string? buildingName)
    {
        var stage = quests.GetNextMainQuestStage();

        if (!quests.EscapedStartDungeon || quests.GameCompleted)
            return new(false, stage, -1, string.Empty, 0, string.Empty);

        if (stage >= WorldQuests.TotalStaffPieces)
        {
            var isImperialPalace = geography.Location.ProvinceIndex == 8
                && buildingKind == ShopRules.BuildingKindPalace;
            return new(isImperialPalace, stage, 8, string.Empty, ShopRules.BuildingKindPalace, string.Empty);
        }

        if (!content.IsLoaded)
            return new(false, stage, -1, string.Empty, 0, string.Empty);

        var mq = content.Catalog.Tables.Domains.WorldDomain.Quests.Main;
        var expectedProvince = mq.MainQuestProvinces[stage];
        var expectedTown = mq.MainQuestTowns[stage];
        var rawBuilding = mq.MainQuestBuildings[stage];
        var expectedKind = rawBuilding == 0
            ? ShopRules.BuildingKindPalace
            : rawBuilding == ShopRules.BuildingKindMagesGuild
                ? ShopRules.BuildingKindMagesGuild
                : ShopRules.BuildingKindTemple;
        var expectedTemple = expectedKind == ShopRules.BuildingKindTemple ? mq.MainQuestTemples[stage] : string.Empty;

        var matches = geography.Location.ProvinceIndex == expectedProvince
            && string.Equals(geography.Location.LocationName, expectedTown, StringComparison.OrdinalIgnoreCase)
            && buildingKind == expectedKind
            && (expectedKind != ShopRules.BuildingKindTemple
                || string.IsNullOrEmpty(buildingName)
                || string.Equals(buildingName, expectedTemple, StringComparison.OrdinalIgnoreCase));

        return new(matches, stage, expectedProvince, expectedTown, expectedKind, expectedTemple);
    }
}
