namespace ArenaRE;

/// <summary>Inputs for assembling the Modern 320x200 transparent HUD, weapon, modal, dissolve, and cursor overlay texture.</summary>
public readonly record struct ModernOverlayFrameInput(
    ClassicFramebuffer SourceFramebuffer,
    Vec2i CursorPos,
    Vec2i ViewportCursorPos,
    int CursorRegion,
    ModernOverlayFlags Flags,
    Vec2i? PrePhysicsTile,
    string? RestBannerText)
{
    public bool DrawLiveOverlays => (Flags & ModernOverlayFlags.DrawLiveOverlays) != 0;
    public bool DrawWeapon => (Flags & ModernOverlayFlags.DrawWeapon) != 0;
    public bool DrawCursor => (Flags & ModernOverlayFlags.DrawCursor) != 0;
    public bool ExtendBoatEdges => (Flags & ModernOverlayFlags.ExtendBoatEdges) != 0;
    public bool IsModalOpen => (Flags & ModernOverlayFlags.IsModalOpen) != 0;
    public bool IsFullViewportModal => (Flags & ModernOverlayFlags.IsFullViewportModal) != 0;
    public bool IsDissolving => (Flags & ModernOverlayFlags.IsDissolving) != 0;
    public bool IsDissolvingOut => (Flags & ModernOverlayFlags.IsDissolvingOut) != 0;
    public bool BlankViewport => (Flags & ModernOverlayFlags.BlankViewport) != 0;
    public bool PresentOpaqueFramebuffer => (Flags & ModernOverlayFlags.PresentOpaqueFramebuffer) != 0;
    public bool HideCompass => (Flags & ModernOverlayFlags.HideCompass) != 0;
    public bool DissolveFromBlack => (Flags & ModernOverlayFlags.DissolveFromBlack) != 0;
}
