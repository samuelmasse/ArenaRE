var bridge = new BridgeSetup("ArenaRE")
    .WithHost(static (root, host) =>
    {
        var lookup = new ArenaREBridgeLookup(root.Get<InjectorScopeGraph>());
        host.AddSectionProvider(new ArenaREBridgeSections(lookup));
        host.AddActionProvider(new ArenaREBridgeActions(lookup));
    });

return GameLauncher.RunDev<RootLoadState>(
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
        ConfigureRoot = static root => root.Add(new RootFailSafeConfig { Enabled = false }),
    },
    args,
    bridge);
