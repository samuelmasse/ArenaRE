namespace ArenaRE;

/// <summary>Active gameplay modal selection, list scroll, loot index, and camp room hours.</summary>
public struct PlayModalSelectionState
{
    /// <summary>Active foreground modal overlay.</summary>
    public ActivePlayModal Modal;

    /// <summary>Active floor loot bag registry index.</summary>
    public int ActiveLootIndex;

    /// <summary>Top scroll offset for list/bar-list modals.</summary>
    public int ListScroll;

    /// <summary>Highlighted row index for list/bar-list modals.</summary>
    public int ListSelected;

    /// <summary>Remaining rented tavern room hours captured when opening camp options.</summary>
    public int ActiveCampRoomHours;

    /// <summary>Whether closing an active spell or item picker must flush the deferred minute clock and PIT tick.</summary>
    public bool PendingPickerClockTick;
}
