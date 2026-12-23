namespace ArenaRE;

/// <summary>Initializes application-scoped Vulkan presentation and graphic asset caches.</summary>
[AppLoader]
public class AppFrontendLoader(
    AppLaunchOptions options,
    AppRenderSettings renderSettings,
    AppArenaContent content,
    AppAssetCache assets,
    AppVulkanPresenter presenter,
    AppAudio audio)
{
    /// <summary>Loads the Classic Vulkan 1.3 presenter, opens audio, and warms core assets.</summary>
    public void Run()
    {
        renderSettings.FrameDelay = options.InitialFrameDelay;
        presenter.Load();

        if (content.IsLoaded)
        {
            assets.WarmCoreAssets();
            audio.Open();
        }
    }
}
