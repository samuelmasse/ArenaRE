namespace ArenaRE;

/// <summary>Travel-map dungeon unlock target produced by a Main Quest contact or Artifact informant.</summary>
/// <param name="Province">Province whose dungeon was unlocked in <see cref="CityDataTable"/>, if any.</param>
/// <param name="DungeonLocalIndex">Dungeon index within the province's 16 dungeons, if unlocked.</param>
/// <param name="IsStaffDungeon">True for a Part 2 Staff Dungeon; false for Clue or Artifact dungeons.</param>
public readonly record struct QuestDungeonUnlock(
    int? Province,
    int? DungeonLocalIndex,
    bool IsStaffDungeon);
