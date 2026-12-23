namespace ArenaRE;

/// <summary>Active menu mode, list scroll, cursor position, and reply text for NPC dialogue.</summary>
public struct NpcTalkMenuState
{
    /// <summary>Active dialogue sub-screen.</summary>
    public NpcTalkMenuMode Mode;
    /// <summary>Highlighted row index inside stacked menus.</summary>
    public int SelectedMenuIndex;
    /// <summary>Highlighted row index inside scrollable building/category lists.</summary>
    public int ListSelected;
    /// <summary>Top scroll index inside scrollable building/category lists.</summary>
    public int ListScroll;
    /// <summary>Classic 320x200 mouse cursor coordinate.</summary>
    public Vec2i CursorPos;
    /// <summary>Raw mouse cursor coordinate captured when the active stacked menu opened.</summary>
    public Vec2i OpenedCursorPos;
    /// <summary>Whether dismissing the current text reply exits dialogue immediately.</summary>
    public bool CloseAfterReply;
    /// <summary>Latest dialogue or direction reply text shown in the modal text box.</summary>
    public string DialogueText;
}
