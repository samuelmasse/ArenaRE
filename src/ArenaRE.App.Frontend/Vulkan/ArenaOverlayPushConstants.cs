namespace ArenaRE;

/// <summary>48-byte push constants for the transparent HUD, first-person weapon, modal, and cursor overlay pass.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ArenaOverlayPushConstants
{
    /// <summary>Centered 4:3 destination rectangle in normalized swapchain UVs (left, top, right, bottom).</summary>
    public Vec4 DestRect;
    /// <summary>Overlay source resolution in pixels (320x200).</summary>
    public Vec2u OverlaySize;
    /// <summary>Normalized Y coordinate where the opaque bottom HUD panel begins (147 / 200).</summary>
    public float HudTopFrac;
    /// <summary>Bit 0 = render styled widescreen side wings; bit 1 = extend boat prow edges across widescreen margins.</summary>
    public uint Flags;
    /// <summary>Widescreen HUD wing base stone RGB (XYZ) and trim brightness (W).</summary>
    public Vec4 WingTint;
}
