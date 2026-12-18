namespace ArenaRE;

/// <summary>Modal dissolve direction, palette/black-VRAM hold flags, and traveling animation frame state.</summary>
public struct TravelTransitionState
{
    /// <summary>Whether the active pixel dissolve is dismissing the Journey Summary back to the province map.</summary>
    public bool ModalDissolvingOut;
    /// <summary>Whether mouse button release must be observed before accepting another click.</summary>
    public bool AwaitingModalMouseRelease;
    /// <summary>Holds cleared black VRAM while uploading or fading palettes.</summary>
    public bool HoldBlackVram;
    /// <summary>Draws only the sword cursor over cleared black VRAM during map departure epilogue.</summary>
    public bool HoldDepartureCursorOnBlack;
    /// <summary>Uploads the world palette during <see cref="HoldBlackVram"/> before returning to the 3D level.</summary>
    public bool HoldWorldPalette;
    /// <summary>Frozen cursor position captured when beginning a fade-out transition.</summary>
    public Vec2i FadeOutCursorPos;
    /// <summary>Active frame index in <c>HORSE.DFA</c> or fallback <c>TRAVEL.CFA</c>.</summary>
    public int TravelAnimFrame;
    /// <summary>Final total overland journey days recorded for the departure sequence.</summary>
    public int TotalJourneyDays;
}
