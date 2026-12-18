namespace ArenaRE;

/// <summary>Travel map settlement icons, label offsets, terrain speed block, and region hit rects unpacked from the executable.</summary>
public readonly record struct TravelMapIcons(
    string CityIconName,
    string TownIconName,
    string VillageIconName,
    string DungeonIconName,
    byte[] LabelAboveOffsets,
    byte[] TerrainSpeedBlock,
    Box2i[] WorldWindowRects,
    Box2i[] ProvinceWindowRects);
