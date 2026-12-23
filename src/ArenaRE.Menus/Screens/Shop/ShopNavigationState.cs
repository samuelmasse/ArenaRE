namespace ArenaRE;

/// <summary>Active stacked menu page, list selection, overlay, status message, and cursor coordinates.</summary>
public struct ShopNavigationState
{
    /// <summary>Active stacked menu page.</summary>
    public ShopMenuPage ActiveMenuPage;

    /// <summary>Active scrollable list purpose.</summary>
    public ShopListPurpose ActiveListPurpose;

    /// <summary>Active foreground overlay.</summary>
    public ShopOverlayKind ActiveOverlay;

    /// <summary>Dialogue or status line displayed in the bottom panel.</summary>
    public string StatusMessage;

    /// <summary>Classic 320x200 mouse cursor position.</summary>
    public Vec2i CursorPos;

    /// <summary>Current top scroll row of the active list window.</summary>
    public int ListScroll;

    /// <summary>Current highlighted index of the active list window.</summary>
    public int ListSelected;

    /// <summary>Raw classic cursor position captured when a stacked menu or Yes/No prompt opened.</summary>
    public Vec2i StackedMenuOpenCursor;
}
