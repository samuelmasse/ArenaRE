namespace ArenaRE;

/// <summary>Static definition of one of the 8 Staff of Chaos Main Quest stages.</summary>
/// <param name="Stage">Zero-based main quest stage index (0..7).</param>
/// <param name="ProvinceIndex">Tamriel province index (0..7) holding the contact and dungeons.</param>
/// <param name="TownName">Contact city or town name.</param>
/// <param name="ContactBuilding">Contact building kind label (Palace, Mages Guild, or Temple).</param>
/// <param name="ClueItemName">Part 1 clue item recovered before unlocking the Staff dungeon.</param>
/// <param name="StaffDungeonName">Part 2 hand-crafted Staff of Chaos dungeon name.</param>
/// <param name="SplashImageName">Dungeon intro splash image asset name.</param>
/// <param name="DreamTemplateId">TEMPLATE.DAT text ID for Ria Silmane's dream vision.</param>
public readonly record struct StaffStageDef(
    int Stage,
    int ProvinceIndex,
    string TownName,
    string ContactBuilding,
    string ClueItemName,
    string StaffDungeonName,
    string SplashImageName,
    int DreamTemplateId);
