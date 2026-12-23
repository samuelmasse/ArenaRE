namespace ArenaRE;

/// <summary>Groups the retro procedural texture, BSA sprite, and dynamic GPU surface services for clean host disposal.</summary>
[App]
public class ArenaRetroTheme(
    ArenaRetroTextures textures,
    ArenaRetroSprites sprites,
    ArenaRetroDynamicSprites dynamicSprites,
    ModernMenuFocus focus)
{
    /// <summary>Gets the seamless procedural retro texture provider.</summary>
    public ArenaRetroTextures Textures => textures;
    /// <summary>Gets the unpacked classic BSA sprite provider.</summary>
    public ArenaRetroSprites Sprites => sprites;
    /// <summary>Gets the dynamic HUD/paperdoll/map GPU texture updater.</summary>
    public ArenaRetroDynamicSprites DynamicSprites => dynamicSprites;
    /// <summary>Gets the shared Modern UI pointer vs keyboard/gamepad focus state.</summary>
    public ModernMenuFocus Focus => focus;

    /// <summary>Disposes all procedural, unpacked, and dynamic GPU textures owned by Modern UI.</summary>
    public void DisposeAll()
    {
        dynamicSprites.Dispose();
        sprites.Dispose();
        textures.Dispose();
    }
}
