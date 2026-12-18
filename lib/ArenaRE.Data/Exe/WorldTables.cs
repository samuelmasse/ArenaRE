namespace ArenaRE;

/// <summary>Static world, city layout, climate, weather, holiday, and travel tables extracted from ACD.EXE.</summary>
public readonly record struct WorldTables
{
    public const int TerrainClassCount = 7;
    public const int WeatherStateCount = 8;
    public const int HolidayCount = 15;
    public const int HolidayEntryBytes = 6;

    public required byte[] PlainCityTemplateIds { get; init; }
    public required byte[][] ReservedCityBlockLists { get; init; }
    public required Vec2i[] CityFieldStartPositions { get; init; }
    public required Vec2i[] TownWalledStartPositions { get; init; }
    public required Vec2i[] TownPlainStartPositions { get; init; }
    public required Vec2i[] VillageWalledStartPositions { get; init; }
    public required Vec2i[] VillagePlainStartPositions { get; init; }
    public required Vec2i[] CityWalledStartPositions { get; init; }
    public required Vec2i[] CityPlainStartPositions { get; init; }
    public required string[] CityTemplateFormats { get; init; }
    public required string ImperialTemplateName { get; init; }
    public required byte[] RegionClimates { get; init; }
    public required byte[] WeatherSeasonGroups { get; init; }
    public required byte[][] WeatherSeasonTables { get; init; }
    public required byte[] HolidayShopData { get; init; }
    public required string[] HolidayNames { get; init; }
    public required byte[] TerrainBaseSpeeds { get; init; }
    public required byte[][] TerrainWeatherPct { get; init; }
    public required byte[] TerrainPaletteBytes { get; init; }
    public required ushort[] CityBlockVariationCounts { get; init; }
    public required string[] CityBlockCodes { get; init; }
    public required CityBlockFillEntry[] CityBlockFillTable { get; init; }
}
