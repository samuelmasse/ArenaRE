namespace ArenaRE;

/// <summary>Level-up bonus allocation display parameters passed to <see cref="LevelCharSheetRenderer"/>.</summary>
public readonly record struct CharSheetBonusView(
    int BonusPoints,
    bool InLevelUpMode,
    int SelectedAttr);
