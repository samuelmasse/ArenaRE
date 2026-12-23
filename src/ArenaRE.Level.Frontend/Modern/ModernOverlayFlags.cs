namespace ArenaRE;

/// <summary>Bit flags controlling Modern 320x200 overlay composition, modal masking, and cursor presentation.</summary>
[Flags]
public enum ModernOverlayFlags : ushort
{
    /// <summary>No overlay flags set.</summary>
    None = 0,
    /// <summary>Draw live foreground HUD overlays (compass, status effects, notifications).</summary>
    DrawLiveOverlays = 0b0000_0000_0001,
    /// <summary>Draw the first-person weapon, spell-cast hands, or boat prow overlay.</summary>
    DrawWeapon = 0b0000_0000_0010,
    /// <summary>Draw the classic software cursor overlay.</summary>
    DrawCursor = 0b0000_0000_0100,
    /// <summary>Extend the horizontal boat prow edges across widescreen side wings.</summary>
    ExtendBoatEdges = 0b0000_0000_1000,
    /// <summary>A gameplay modal overlay is currently open or held.</summary>
    IsModalOpen = 0b0000_0001_0000,
    /// <summary>The active modal occupies the full 320x200 viewport.</summary>
    IsFullViewportModal = 0b0000_0010_0000,
    /// <summary>A classic pixel dissolve transition is currently in flight.</summary>
    IsDissolving = 0b0000_0100_0000,
    /// <summary>The active pixel dissolve is revealing the world back out of a modal.</summary>
    IsDissolvingOut = 0b0000_1000_0000,
    /// <summary>The 3D viewport is blanked behind the overlay.</summary>
    BlankViewport = 0b0001_0000_0000,
    /// <summary>Present the source framebuffer opaquely without a transparent 3D window.</summary>
    PresentOpaqueFramebuffer = 0b0010_0000_0000,
    /// <summary>Suppress the top compass overlay for the current modal or transition.</summary>
    HideCompass = 0b0100_0000_0000,
    /// <summary>The active dissolve-in originated from a blank black 3D viewport.</summary>
    DissolveFromBlack = 0b1000_0000_0000,
}
