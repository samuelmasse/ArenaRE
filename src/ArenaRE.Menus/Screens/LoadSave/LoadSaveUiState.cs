namespace ArenaRE;

/// <summary>Interactive mode, selection, notice, and callback state for <see cref="LoadSaveState"/>.</summary>
public struct LoadSaveUiState
{
    /// <summary>Whether the screen is loading or saving.</summary>
    public LoadSaveMode Mode;

    /// <summary>Whether cancelling returns to the Title Menu instead of the active level.</summary>
    public bool ReturnToTitle;

    /// <summary>Currently selected save slot index (0..9).</summary>
    public int SelectedIndex;

    /// <summary>Cursor position in 320x200 classic coordinates.</summary>
    public Vec2i CursorPos;

    /// <summary>Optional modal notice text displayed over the slot list.</summary>
    public string? NoticeText;

    /// <summary>Whether saving was refused because of a restricted building interior.</summary>
    public bool SaveRefused;

    /// <summary>Optional callback persisting the active world into the selected slot.</summary>
    public Func<int, string, bool>? SaveAction;

    /// <summary>Optional callback returning to gameplay after saving or cancelling.</summary>
    public Action? ReturnAction;
}
