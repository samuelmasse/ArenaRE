namespace ArenaRE;

/// <summary>Inputs for compositing a level-scoped 3D subscreen overlay (NPC dialogue or building services) over Modern Vulkan 3D.</summary>
public readonly record struct ModernSubscreenOverlayInput(
    ClassicFramebuffer SourceFramebuffer,
    Vec2i CursorPos,
    int BottomPanelTopY,
    bool DrawCursor,
    bool HasForegroundDiff,
    bool IsDissolving,
    bool BlankViewport,
    bool DissolveFromBlack);
