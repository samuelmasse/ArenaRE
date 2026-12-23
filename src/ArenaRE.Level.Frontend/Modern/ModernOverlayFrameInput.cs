namespace ArenaRE;

/// <summary>Inputs for assembling the Modern 320x200 transparent HUD, weapon, modal, dissolve, and cursor overlay texture.</summary>
public readonly record struct ModernOverlayFrameInput(
    ClassicFramebuffer SourceFramebuffer,
    Vec2i CursorPos,
    Vec2i ViewportCursorPos,
    int CursorRegion,
    bool DrawLiveOverlays,
    bool DrawWeapon,
    bool DrawCursor,
    bool ExtendBoatEdges,
    bool IsModalOpen,
    bool IsFullViewportModal,
    bool IsDissolving,
    bool IsDissolvingOut,
    bool BlankViewport,
    bool PresentOpaqueFramebuffer,
    bool HideCompass,
    Vec2i? PrePhysicsTile,
    string? RestBannerText,
    bool DissolveFromBlack);
