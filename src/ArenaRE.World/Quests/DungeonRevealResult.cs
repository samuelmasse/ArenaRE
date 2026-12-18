namespace ArenaRE;

/// <summary>Result of revealing or picking a dungeon entry in <see cref="CityDataTable"/>.</summary>
/// <param name="ProvinceIndex">Province index (0..8).</param>
/// <param name="DungeonLocalIndex">Dungeon index within the province's 16 dungeons.</param>
/// <param name="CityDataLocationIndex">Absolute index inside <see cref="ProvinceRecord.Locations"/>.</param>
/// <param name="Position">World map coordinates of the dungeon.</param>
/// <param name="UpdatedCityData">Updated <see cref="CityDataTable"/> carrying the discovered flag.</param>
public readonly record struct DungeonRevealResult(
    int ProvinceIndex,
    int DungeonLocalIndex,
    int CityDataLocationIndex,
    Vec2i Position,
    CityDataTable UpdatedCityData);
