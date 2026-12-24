namespace ArenaRE;

/// <summary>Complete per-frame rendering context passed into <see cref="LevelCharSheetRenderer"/>.</summary>
public readonly record struct CharSheetRenderContext(
    CharSheetPageView Page,
    CharSheetBonusView Bonus,
    CharSheetNameEditView NameEdit,
    CharSheetOverlayView Overlays)
{
    /// <summary>Creates a basic character sheet render context without inline editing or modal overlays.</summary>
    public static CharSheetRenderContext CreateSimple(
        int page,
        bool showSpells,
        int selectedRow,
        int scroll,
        int bonusPoints,
        int selectedAttr,
        Vec2i cursorPos) => new(
            new(page, showSpells, selectedRow, scroll, cursorPos, true, false, false),
            new(bonusPoints, bonusPoints > 0, selectedAttr),
            new(false, null, 0, false),
            new(new(null, CharSheetLayout.SheetTextDesc, CharSheetLayout.SheetTextBright), null, 0, false, null, null, default, null));
}
