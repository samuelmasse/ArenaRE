namespace ArenaRE;

/// <summary>Main quest progress and side-quest records decoded from or encoded into a DOS game-state block.</summary>
public readonly record struct DosSaveQuestData(
    bool StartDungeonActive,
    bool StaffActive,
    byte StaffPieces,
    byte StaffPieceMask,
    List<DosSaveSideQuestEntry> SideQuests);
