namespace ArenaRE;

/// <summary>Owns ArenaRE application startup, symmetric teardown registration, and entry state routing.</summary>
[App]
public class AppStart(
    RootScreen screen,
    RootUnload unload,
    InjectorScopeGraph scopes,
    AppScope app,
    AppArenaContent content,
    AppLaunchOptions options,
    AppWorldLifecycle lifecycle,
    AppOverlayScript overlayScript)
{
    /// <summary>Runs <see cref="AppLoaderScope"/>, registers teardown, and opens intro, title menu, or missing-files setup.</summary>
    public void Run()
    {
        scopes.Run<AppLoaderScope>(app, static loader =>
        {
            loader.Get<AppLoader>().Run();
            loader.Get<AppFrontendLoader>().Run();
        });
        overlayScript.Attach();
        unload.Add(() =>
        {
            overlayScript.Detach();
            lifecycle.UnloadWorld();
            scopes.Run<AppLoaderScope>(app, static loader =>
            {
                loader.Get<AppFrontendUnloader>().Run();
                loader.Get<AppUnloader>().Run();
            });
            scopes.End(app);
        });

        screen.IsVisible = true;

        if (!content.IsLoaded)
        {
            lifecycle.OpenMissingGameFiles();
            return;
        }

        EnterTitleFlow();
    }

    /// <summary>Transitions into the intro sequence, Title Menu, or quick-start dungeon per launch flags.</summary>
    public void EnterTitleFlow()
    {
        if (options.QuickStart)
            lifecycle.QuickStartImperialDungeon();
        else if (options.SkipIntro)
            lifecycle.OpenTitleMenu();
        else lifecycle.OpenIntroSequence();
    }
}
