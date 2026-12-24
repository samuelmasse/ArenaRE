namespace ArenaRE;

/// <summary>Saved modal-entry cursor poses, active message box payload, and active riddle prompt state.</summary>
public struct PlayModalCursorState
{
    /// <summary>Cursor position captured when opening a gameplay modal.</summary>
    public Vec2i ModalOpenCursorPos;

    /// <summary>Cursor region captured when opening a gameplay modal.</summary>
    public int ModalOpenCursorRegion;

    /// <summary>Cursor position captured when opening the Camp Rest menu.</summary>
    public Vec2i CampRestOpenCursorPos;

    /// <summary>Cursor position captured when opening the Quit Confirmation menu.</summary>
    public Vec2i QuitConfirmOpenCursorPos;

    /// <summary>Cursor region captured when opening the Camp Rest menu.</summary>
    public int CampRestOpenCursorRegion;

    /// <summary>Active blocking marble message box payload, if open.</summary>
    public PlayMessageBoxData? ActiveMessageBox;

    /// <summary>Active parsed dungeon riddle prompt, if open.</summary>
    public RiddlePromptState? ActiveRiddle;

    /// <summary>Pre-physics player tile preserved across a blocking riddle prompt.</summary>
    public Vec2i PendingRiddlePrePhysicsTile;
}
