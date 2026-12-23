namespace ArenaRE;

/// <summary>Inline rename, delete-confirm cursor, and stale-backdrop spell state for <see cref="CharSheetSpellbookState"/>.</summary>
public struct CharSheetSpellbookEditState
{
    /// <summary>Whether inline spell renaming is active on <c>CHARSPEL.IMG</c>.</summary>
    public bool IsRenaming;

    /// <summary>Classic single-line editor for renaming the currently displayed spell.</summary>
    public ClassicLineEdit? NameEdit;

    /// <summary>Cursor position recorded when the spell deletion confirmation dialog opened.</summary>
    public Vec2i DeleteConfirmOpenedCursorPos;

    /// <summary>Cached spell record kept visible after deleting the final spell without advancing pages.</summary>
    public SpellDefinition? StaleDisplayedSpell;
}
