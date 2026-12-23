namespace ArenaRE;

/// <summary>Active page, list selection, cursor, and backdrop flags passed to <see cref="LevelCharSheetRenderer"/>.</summary>
public readonly record struct CharSheetPageView(
    int Page,
    bool ShowSpells,
    int SelectedRow,
    int Scroll,
    Vec2i CursorPos,
    bool DrawCursor,
    bool BackdropPanelOnly,
    bool ReturnedFromSpellbook);
