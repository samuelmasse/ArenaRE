namespace ArenaRE;

/// <summary>Loads classic 3D textures, sprites, lighting tables, sky panoramas, and world palette for <see cref="LevelScope"/>.</summary>
[LevelLoader]
public class LevelFrontendLoader(
    AppAssetCache assets,
    AppFramebuffer appFramebuffer,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelClassicSkyRenderer skyRenderer)
{
    /// <summary>Loads level textures, binds PAL.COL, and initializes lighting, street lamps, and outdoor sky panoramas.</summary>
    public void Run()
    {
        var framebuffer = appFramebuffer.Screen;
        textures.Load();

        if (assets.WorldPalette != null)
            framebuffer.SetPalette(assets.WorldPalette);

        lightEngine.InitializeForLevel(framebuffer);
        skyRenderer.PrepareAreaSkyOrPalette(framebuffer, false);
    }
}
