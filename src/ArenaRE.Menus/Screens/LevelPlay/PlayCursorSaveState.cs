namespace ArenaRE;

/// <summary>Cross-subscreen cursor restoration, clipping bottom, and live level-up return flags.</summary>
public struct PlayCursorSaveState
{
    /// <summary>Whether a HUD interface redraw erased the persistent bar cursor on the last tick.</summary>
    public bool LastTickHudErasedBarCursor;

    /// <summary>Cursor region preserved across fade-out and subscreen returns (<c>-1</c> when unset).</summary>
    public int SavedFadeCursorRegion;

    /// <summary>Classic cursor position preserved across fade-out and subscreen returns.</summary>
    public Vec2i SavedFadeCursorPos;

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

    /// <summary>Bitmask of per-tick cursor suppression, bar-overdraw, and clip-preserve flags.</summary>
    public byte PrevTickCursorSuppressMask;

    /// <summary>Gets or sets whether status bars were redrawn on top of the persistent HUD bar cursor on the last tick.</summary>
    public bool LastTickStatusBarsOverBarCursor
    {
        readonly get => (PrevTickCursorSuppressMask & 4) != 0;
        set => PrevTickCursorSuppressMask = value
            ? (byte)(PrevTickCursorSuppressMask | 4)
            : (byte)(PrevTickCursorSuppressMask & ~4);
    }

    /// <summary>Gets or sets whether the next subscreen return preserves <see cref="ActiveClipBottom"/> (HUD-bar click).</summary>
    public bool PreserveClipBottomOnResume
    {
        readonly get => (PrevTickCursorSuppressMask & 8) != 0;
        set => PrevTickCursorSuppressMask = value
            ? (byte)(PrevTickCursorSuppressMask | 8)
            : (byte)(PrevTickCursorSuppressMask & ~8);
    }

    /// <summary>Gets or sets whether resuming from a HUD-bar subscreen applies the deferred outdoor fog pass.</summary>
    public bool PendingPostSubscreenFogOverlay
    {
        readonly get => (PrevTickCursorSuppressMask & 16) != 0;
        set => PrevTickCursorSuppressMask = value
            ? (byte)(PrevTickCursorSuppressMask | 16)
            : (byte)(PrevTickCursorSuppressMask & ~16);
    }
}
