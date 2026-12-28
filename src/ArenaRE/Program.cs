return GameLauncher.RunRelease<RootLoadState>(
    new()
    {
        GameName = ArenaLaunchRegistration.GameName,
        EnvPrefix = ArenaLaunchRegistration.EnvPrefix,
        Description = ArenaLaunchRegistration.Description,
        CreateGraphicsHost = static () => new GlfwVulkanHost(),
        ConfigureConfig = ArenaLaunchRegistration.Configure,
        CreateSharedSetups = static (_, _) =>
        [
            new UiSetup(),
            new EngineShortcutsSetup(),
            new PerfOverlaySetup(new() { CycleBindings = [InputBinding.Key(Keys.F9)] }),
        ],
    },
    args);
