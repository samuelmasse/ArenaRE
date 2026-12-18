namespace ArenaRE;

/// <summary>Character sheet attribute cursor, class scrollbar drag, race bio step, and delayed arrow click state.</summary>
public struct CharCreationSheetState
{
    /// <summary>Selected attribute row index (0..7) on the character sheet.</summary>
    public int SelectedAttr;
    /// <summary>Whether the first-time bonus-point notice has been acknowledged.</summary>
    public bool AttrNoted;
    /// <summary>Whether the 18-class list scrollbar thumb is currently being dragged.</summary>
    public bool DraggingClassScrollbar;
    /// <summary>Zero-based step index (0..3) within the province acceptance bio sequence.</summary>
    public int BioStep;
    /// <summary>Rolled and expanded racial lore body cached on entering BioStep 1.</summary>
    public string? ProvinceFactText;
    /// <summary>Pending delayed attribute arrow click delta (+1 or -1), or 0 when idle.</summary>
    public int PendingAttrClickDelta;
    /// <summary>Countdown timer before applying a delayed attribute arrow click.</summary>
    public double PendingAttrClickTimer;
}
