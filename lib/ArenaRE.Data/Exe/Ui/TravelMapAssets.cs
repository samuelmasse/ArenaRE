namespace ArenaRE;

/// <summary>Travel map backdrop, marker, outline, and animation filenames unpacked from the executable.</summary>
public readonly record struct TravelMapAssets(
    string TerrainImageName,
    string TravelAnimName,
    string BlinkMarkerName,
    string OutMarkerName,
    string StaffDungeonCifName,
    string ProvinceOutlineCifName,
    string MapBtnsMnuName,
    string TamrielMnuName);
