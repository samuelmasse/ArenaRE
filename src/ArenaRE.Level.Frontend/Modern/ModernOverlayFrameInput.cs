namespace ArenaRE;

/// <summary>Inputs for assembling the Modern 320x200 transparent HUD, weapon, modal, dissolve, and cursor overlay texture.</summary>
public readonly record struct ModernOverlayFrameInput(
    ClassicFramebuffer SourceFramebuffer,
    Vec2i CursorPos,
    int CursorRegion,
    bool DrawLiveOverlays,
    bool DrawWeapon,
    bool DrawCursor,
    bool IsModalOpen,
    bool IsFullViewportModal,
    bool IsDissolving,
    bool IsDissolvingOut,
    bool BlankViewport,
    bool PresentOpaqueFramebuffer,
    bool HideCompass,
    Vec2i? PrePhysicsTile,
    string? RestBannerText);
