namespace ArenaRE;

/// <summary>Complete frame view-model consumed by <see cref="LevelShopServiceRenderer.Render(in ShopRenderModel)"/>.</summary>
/// <param name="Chrome">Banner, stacked menu, dialogue, and presentation flags.</param>
/// <param name="Overlay">Active foreground overlay.</param>
/// <param name="Payloads">Overlay-specific payloads.</param>
/// <param name="CursorPos">Classic 320x200 cursor coordinate.</param>
public readonly record struct ShopRenderModel(
    ShopChromeView Chrome,
    ShopOverlayKind Overlay,
    ShopOverlayPayloadView Payloads,
    Vec2i CursorPos);
