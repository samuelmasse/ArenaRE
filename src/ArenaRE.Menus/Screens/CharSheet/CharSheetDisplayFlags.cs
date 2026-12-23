namespace ArenaRE;

/// <summary>Lifecycle, hold, spellbook-return, and minimal-draw display flags for <see cref="CharSheetPageState"/>.</summary>
public struct CharSheetDisplayFlags
{
    /// <summary>Whether the state has completed <see cref="CharSheetState.Load"/>.</summary>
    public bool IsLoaded;

    /// <summary>Whether the screen is showing cleared black VRAM during exit.</summary>
    public bool ShowClearedBlack;

    /// <summary>Whether the software cursor is hidden during a page-switch hold.</summary>
    public bool HideCursorDuringHold;

    /// <summary>Whether Page 2 just returned from <c>CHARSPEL.IMG</c>, redrawing raw <c>EQUIP.IMG</c> without header/tabs.</summary>
    public bool ReturnedFromSpellbook;

    /// <summary>Whether classic level-up entry skipped initial panel and palette setup.</summary>
    public bool SkipInitialSheetDraw;

    /// <summary>Whether an attribute adjustment has redrawn text while initial sheet setup was skipped.</summary>
    public bool HasRedrawnMinimalText;
}
