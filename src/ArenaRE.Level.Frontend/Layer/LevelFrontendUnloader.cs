namespace ArenaRE;

/// <summary>Releases level-scoped graphics caches and Vulkan resources on <see cref="LevelScope"/> teardown.</summary>
[LevelLoader]
public class LevelFrontendUnloader(LevelTextureBank textures, LevelVk vk)
{
    /// <summary>Clears decoded textures and sprites and disposes <see cref="LevelVk"/>.</summary>
    public void Run()
    {
        textures.Clear();
        vk.Dispose();
    }
}
