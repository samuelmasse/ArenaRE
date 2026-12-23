namespace ArenaRE;

/// <summary>Cross-subscreen cursor restoration, clipping bottom, and live level-up return flags.</summary>
public struct PlayCursorSaveState
{
    /// <summary>Whether a HUD interface redraw erased the persistent bar cursor on the last tick.</summary>
    public bool LastTickHudErasedBarCursor;

    /// <summary>Cursor region preserved across fade-out and subscreen returns (<c>-1</c> when unset).</summary>
    public int SavedFadeCursorRegion;

    /// <summary>Whether a clean pre-subscreen framebuffer snapshot is stored in <c>SavedSubscreenRestorePixels</c>.</summary>
    public bool HasSavedSubscreenRestore;

    /// <summary>Active vertical clipping bottom (<c>147</c> or <c>200</c>) for modal overlays.</summary>
    public int ActiveClipBottom;

    /// <summary>Whether modal input waits for mouse buttons to release before accepting dismiss clicks.</summary>
    public bool AwaitingModalMouseRelease;

    /// <summary>Whether the next character-sheet return resumes from a live 3D combat level-up.</summary>
    public bool IsLiveLevelUpReturn;

    /// <summary>Whether a live 3D level-up return requires redrawing the HUD interface bars.</summary>
    public bool PendingLiveLevelUpInterfaceRedraw;

    /// <summary>Bitmask of per-tick cursor suppression and bar-overdraw flags (bit 0: until-next-tick, bit 1: viewport, bit 2: bars over bar cursor).</summary>
    public byte PrevTickCursorSuppressMask;

    /// <summary>Gets or sets whether status bars were redrawn on top of the persistent HUD bar cursor on the last tick.</summary>
    public bool LastTickStatusBarsOverBarCursor
    {
        readonly get => (PrevTickCursorSuppressMask & 4) != 0;
        set => PrevTickCursorSuppressMask = value
            ? (byte)(PrevTickCursorSuppressMask | 4)
            : (byte)(PrevTickCursorSuppressMask & ~4);
    }
}
