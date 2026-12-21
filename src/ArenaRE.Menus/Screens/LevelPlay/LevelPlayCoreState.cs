namespace ArenaRE;

/// <summary>Groups per-frame timing, cursor, latched input, modal selection, and load-flag structs for gameplay.</summary>
[Level]
public class LevelPlayCoreState
{
    private PlayModalSelectionState selection;
    private PlayFrameTimingState timing = new()
    {
        LastLoadedWeaponType = 0xFF,
    };
    private PlayCursorFrameState cursorFrame = new()
    {
        LastShakenCursorRegion = -1,
    };
    private PlayCursorSaveState cursorSave = new()
    {
        SavedFadeCursorRegion = -1,
        ActiveClipBottom = ClassicFramebuffer.Height,
    };
    private PlayLatchedInputState latchedInput;
    private PlayLoadFlagState loadFlags;
    private PlayModernInputState modernInput;
    private PlayModernHoldState modernHold;

    /// <summary>Gets a mutable reference to the active modal and list selection state.</summary>
    public ref PlayModalSelectionState Selection => ref selection;

    /// <summary>Gets a mutable reference to the fixed-step timing, weapon frame, and HUD serial state.</summary>
    public ref PlayFrameTimingState Timing => ref timing;

    /// <summary>Gets a mutable reference to the per-tick cursor and shaken-frame cache flags.</summary>
    public ref PlayCursorFrameState CursorFrame => ref cursorFrame;

    /// <summary>Gets a mutable reference to the saved cursor region, clip bottom, and level-up return flags.</summary>
    public ref PlayCursorSaveState CursorSave => ref cursorSave;

    /// <summary>Gets a mutable reference to the edge-triggered inputs latched between gameplay ticks.</summary>
    public ref PlayLatchedInputState LatchedInput => ref latchedInput;

    /// <summary>Gets a mutable reference to the next-load transition flags and last requested transition.</summary>
    public ref PlayLoadFlagState LoadFlags => ref loadFlags;

    /// <summary>Gets a mutable reference to the per-frame Modern UI gameplay input override.</summary>
    public ref PlayModernInputState ModernInput => ref modernInput;

    /// <summary>Gets a mutable reference to Modern Classic-UI VRAM hold flags and pre-physics tile state.</summary>
    public ref PlayModernHoldState ModernHold => ref modernHold;
}
