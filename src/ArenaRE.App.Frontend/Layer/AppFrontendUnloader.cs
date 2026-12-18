namespace ArenaRE;

/// <summary>Releases application-scoped caches and Vulkan resources in one sweep.</summary>
[AppLoader]
public class AppFrontendUnloader(AppAssetCache assets, AppAudio audio, AppVk vk)
{
    /// <summary>Stops audio, clears cached graphic assets, and disposes <see cref="AppVk"/>.</summary>
    public void Run()
    {
        audio.Close();
        assets.Clear();
        vk.Dispose();
    }
}
