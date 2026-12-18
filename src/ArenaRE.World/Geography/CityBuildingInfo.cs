namespace ArenaRE;

/// <summary>Generated city building directory entry (taverns, temples, stores, guilds, palace).</summary>
/// <param name="BuildingKind">Interior building kind code (1=Palace, 4=Tavern, 5=Temple, 6=EquipmentStore, 7=MagesGuild).</param>
/// <param name="Tile">Doorway map tile coordinate inside the city wall grid.</param>
/// <param name="GeneratedName">Procedurally generated building name.</param>
/// <param name="ShopLevel">Generated shop inventory or service level.</param>
/// <param name="ShopQuality">Generated shop quality factor.</param>
/// <param name="PriceFactor">Generated shop pricing or mood factor.</param>
/// <param name="RawName">Unexpanded template name preserving late macro expansion when present.</param>
/// <param name="PlaceSeed">Packed building square and place-record word seeds.</param>
public readonly record struct CityBuildingInfo(
    int BuildingKind,
    Vec2i Tile,
    string GeneratedName,
    int ShopLevel,
    int ShopQuality,
    int PriceFactor,
    string RawName,
    CityPlaceSeed PlaceSeed)
{
    /// <summary>Creates a city building entry without raw template text or packed seeds.</summary>
    public CityBuildingInfo(
        int buildingKind,
        Vec2i tile,
        string generatedName,
        int shopLevel,
        int shopQuality,
        int priceFactor)
        : this(buildingKind, tile, generatedName, shopLevel, shopQuality, priceFactor, string.Empty, default) { }
}
