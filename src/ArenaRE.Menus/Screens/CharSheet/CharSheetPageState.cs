namespace ArenaRE;

/// <summary>Active page, list selection, scroll, and fade display flags for <see cref="CharSheetState"/>.</summary>
public struct CharSheetPageState
{
    /// <summary>Whether the state has completed <see cref="CharSheetState.Load"/>.</summary>
    public bool IsLoaded;

    /// <summary>Whether the screen is showing cleared black VRAM during exit.</summary>
    public bool ShowClearedBlack;

    /// <summary>Whether the software cursor is hidden during a page-switch hold.</summary>
    public bool HideCursorDuringHold;

    /// <summary>Whether Page 2 just returned from <c>CHARSPEL.IMG</c>, redrawing raw <c>EQUIP.IMG</c> without header/tabs.</summary>
    public bool ReturnedFromSpellbook;

    /// <summary>Active page index (0=Stats, 1=Equipment/Spellbook).</summary>
    public int Page;

    /// <summary>Whether Page 2 currently shows spells instead of equipment.</summary>
    public bool ShowSpells;

    /// <summary>Selected row index on Page 2.</summary>
    public int SelectedRow;

    /// <summary>Top visible scroll row index on Page 2.</summary>
    public int Scroll;

    /// <summary>Selected attribute row index (0..7) during level-up allocation.</summary>
    public int SelectedAttr;

    /// <summary>Whether classic level-up entry skipped initial panel and palette setup.</summary>
    public bool SkipInitialSheetDraw;

    /// <summary>Whether an attribute adjustment has redrawn text while initial sheet setup was skipped.</summary>
    public bool HasRedrawnMinimalText;

    /// <summary>Whether Page 2 (Equipment/Spellbook) was entered during this session.</summary>
    public bool VisitedEquipmentPage;
}
