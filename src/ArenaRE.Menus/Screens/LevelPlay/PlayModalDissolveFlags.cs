namespace ArenaRE;

/// <summary>Flags governing modal pixel dissolve direction, backdrop restore, and post-dismiss hooks.</summary>
public struct PlayModalDissolveFlags
{
    /// <summary>Whether the active modal dissolve is dissolving OUT rather than IN.</summary>
    public bool ModalDissolvingOut;

    /// <summary>Whether <c>ModalDissolveFromPixels</c> already holds a pre-saved VRAM snapshot.</summary>
    public bool ModalHasPreSavedVram;

    /// <summary>Whether to redraw HUD overlays on modal dismiss completion.</summary>
    public bool ModalDrawHudOnDismiss;

    /// <summary>Whether to suppress cursor rendering until the next tick after modal dismiss.</summary>
    public bool ModalSuppressCursorOnDismiss;

    /// <summary>Whether to re-present <c>drawPage</c> with live view shake after modal dismiss.</summary>
    public bool ModalPresentShakenOnDismiss;

    /// <summary>Cursor region saved when opening a blocking message box (<c>-1</c> when unset).</summary>
    public int ModalSavedCursorRegion;

    /// <summary>Optional continuation invoked once a dissolve-out animation finishes.</summary>
    public Action? PendingModalDissolveAction;
}
