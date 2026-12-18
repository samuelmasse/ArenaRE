namespace ArenaRE;

/// <summary>Inline character name edit display parameters passed to <see cref="LevelCharSheetRenderer"/>.</summary>
public readonly record struct CharSheetNameEditView(
    bool IsEditing,
    string? DraftName,
    int CaretPos,
    bool CursorBlinkOn);
