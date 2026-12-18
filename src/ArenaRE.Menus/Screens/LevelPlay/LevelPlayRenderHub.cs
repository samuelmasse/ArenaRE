namespace ArenaRE;

/// <summary>Groups the active level's frontend rendering, lighting, sky, floor-loader, and input systems.</summary>
[Level]
public class LevelPlayRenderHub(
    MifLevelLoader mifLoader,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelClassicSkyRenderer skyRenderer,
    LevelClassic3DRenderer renderer3D,
    LevelClassicHudRenderer hudRenderer,
    LevelInputController input,
    LevelModernRenderer? modernRenderer)
{
    /// <summary>Gets the MIF/INF floor loader for in-place dungeon stair transitions.</summary>
    public MifLevelLoader MifLoader => mifLoader;

    /// <summary>Gets the active level texture bank.</summary>
    public LevelTextureBank Textures => textures;

    /// <summary>Gets the classic light-table and torch lighting engine.</summary>
    public LevelClassicLightEngine LightEngine => lightEngine;

    /// <summary>Gets the classic sky, weather, outdoor light, and hurt-shake controller.</summary>
    public LevelClassicSkyRenderer SkyRenderer => skyRenderer;

    /// <summary>Gets the classic 320x147 software 3D voxel raycaster.</summary>
    public LevelClassic3DRenderer Renderer3D => renderer3D;

    /// <summary>Gets the classic HUD panel, weapon hands, compass, and cursor renderer.</summary>
    public LevelClassicHudRenderer HudRenderer => hudRenderer;

    /// <summary>Gets the classic gameplay mouse and keyboard input controller.</summary>
    public LevelInputController Input => input;

    /// <summary>Gets the optional Modern native-resolution Vulkan 3D renderer (null in headless verification).</summary>
    public LevelModernRenderer? ModernRenderer => modernRenderer;
}
