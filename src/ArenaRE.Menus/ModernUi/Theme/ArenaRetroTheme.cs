namespace ArenaRE;

/// <summary>Groups the retro procedural texture, BSA sprite, and dynamic GPU surface services for clean host disposal.</summary>
[App]
public class ArenaRetroTheme(
    ArenaRetroTextures textures,
    ArenaRetroSprites sprites,
    ArenaRetroDynamicSprites dynamicSprites,
    AppGamepadGlyphs gamepadGlyphs,
    AppModernControlsIcons controlIcons,
    ModernMenuFocus focus)
{
    /// <summary>Gets the seamless procedural retro texture provider.</summary>
    public ArenaRetroTextures Textures => textures;
    /// <summary>Gets the unpacked classic BSA sprite provider.</summary>
    public ArenaRetroSprites Sprites => sprites;
    /// <summary>Gets the dynamic HUD/paperdoll/map GPU texture updater.</summary>
    public ArenaRetroDynamicSprites DynamicSprites => dynamicSprites;
    /// <summary>Gets the crisp 16x16 procedural gamepad button glyph provider.</summary>
    public AppGamepadGlyphs GamepadGlyphs => gamepadGlyphs;
    /// <summary>Gets the crisp 16x16 pixel-art icons used by Modern Controls.</summary>
    public AppModernControlsIcons ControlIcons => controlIcons;
    /// <summary>Gets the shared Modern UI pointer vs keyboard/gamepad focus state.</summary>
    public ModernMenuFocus Focus => focus;

    /// <summary>Disposes all procedural, unpacked, and dynamic GPU textures owned by Modern UI.</summary>
    public void DisposeAll()
    {
        gamepadGlyphs.Dispose();
        controlIcons.Dispose();
        dynamicSprites.Dispose();
        sprites.Dispose();
        textures.Dispose();
    }
}
