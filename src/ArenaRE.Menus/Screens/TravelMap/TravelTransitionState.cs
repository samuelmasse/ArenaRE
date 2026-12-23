namespace ArenaRE;

/// <summary>Modal dissolve direction, palette/black-VRAM hold flags, and traveling animation frame state.</summary>
public struct TravelTransitionState
{
    private const byte FlagModalDissolvingOut = 0b0000_0001;
    private const byte FlagAwaitingModalMouseRelease = 0b0000_0010;
    private const byte FlagHoldBlackVram = 0b0000_0100;
    private const byte FlagHoldDepartureCursorOnBlack = 0b0000_1000;
    private const byte FlagHoldWorldPalette = 0b0001_0000;
    private const byte FlagWaitingExitPitTick = 0b0010_0000;

    private byte transitionFlags;

    /// <summary>Frozen cursor position captured when beginning a fade-out transition.</summary>
    public Vec2i FadeOutCursorPos;

    /// <summary>Active frame index in <c>HORSE.DFA</c> or fallback <c>TRAVEL.CFA</c>.</summary>
    public int TravelAnimFrame;

    /// <summary>Final total overland journey days recorded for the departure sequence.</summary>
    public int TotalJourneyDays;

    /// <summary>Optional cleared world tail frame held briefly before fading out into a new destination.</summary>
    public TravelHotkeyTailFrame? HotkeyTailFrame;

    /// <summary>Elapsed wall seconds during a single-tick hotkey departure tail hold.</summary>
    public double ExitPitTickElapsed;

    /// <summary>Whether the active pixel dissolve is dismissing the Journey Summary back to the province map.</summary>
    public bool ModalDissolvingOut
    {
        readonly get => (transitionFlags & FlagModalDissolvingOut) != 0;
        set => transitionFlags = value
            ? (byte)(transitionFlags | FlagModalDissolvingOut)
            : (byte)(transitionFlags & ~FlagModalDissolvingOut);
    }

    /// <summary>Whether mouse button release must be observed before accepting another click.</summary>
    public bool AwaitingModalMouseRelease
    {
        readonly get => (transitionFlags & FlagAwaitingModalMouseRelease) != 0;
        set => transitionFlags = value
            ? (byte)(transitionFlags | FlagAwaitingModalMouseRelease)
            : (byte)(transitionFlags & ~FlagAwaitingModalMouseRelease);
    }

    /// <summary>Holds cleared black VRAM while uploading or fading palettes.</summary>
    public bool HoldBlackVram
    {
        readonly get => (transitionFlags & FlagHoldBlackVram) != 0;
        set => transitionFlags = value
            ? (byte)(transitionFlags | FlagHoldBlackVram)
            : (byte)(transitionFlags & ~FlagHoldBlackVram);
    }

    /// <summary>Draws only the sword cursor over cleared black VRAM during map departure epilogue.</summary>
    public bool HoldDepartureCursorOnBlack
    {
        readonly get => (transitionFlags & FlagHoldDepartureCursorOnBlack) != 0;
        set => transitionFlags = value
            ? (byte)(transitionFlags | FlagHoldDepartureCursorOnBlack)
            : (byte)(transitionFlags & ~FlagHoldDepartureCursorOnBlack);
    }

    /// <summary>Uploads the world palette during <see cref="HoldBlackVram"/> before returning to the 3D level.</summary>
    public bool HoldWorldPalette
    {
        readonly get => (transitionFlags & FlagHoldWorldPalette) != 0;
        set => transitionFlags = value
            ? (byte)(transitionFlags | FlagHoldWorldPalette)
            : (byte)(transitionFlags & ~FlagHoldWorldPalette);
    }

    /// <summary>Whether the hotkey departure tail frame is waiting for one game tick before fading out.</summary>
    public bool WaitingExitPitTick
    {
        readonly get => (transitionFlags & FlagWaitingExitPitTick) != 0;
        set => transitionFlags = value
            ? (byte)(transitionFlags | FlagWaitingExitPitTick)
            : (byte)(transitionFlags & ~FlagWaitingExitPitTick);
    }
}
