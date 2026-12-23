namespace ArenaRE;

/// <summary>Active page, list selection, scroll, and display flags for <see cref="CharSheetState"/>.</summary>
public struct CharSheetPageState
{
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

    /// <summary>Whether Page 2 (Equipment/Spellbook) was entered during this session.</summary>
    public bool VisitedEquipmentPage;

    /// <summary>Lifecycle, fade-hold, and minimal-draw display flags.</summary>
    public CharSheetDisplayFlags Display;
}
