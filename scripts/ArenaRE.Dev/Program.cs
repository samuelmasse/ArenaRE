var bridge = new BridgeSetup("ArenaRE")
    .WithHost(static (root, host) =>
    {
        var lookup = new ArenaREBridgeLookup(root.Get<InjectorScopeGraph>());
        host.AddSectionProvider(new ArenaREBridgeSections(lookup));
        host.AddActionProvider(new ArenaREBridgeActions(lookup));
    });
var perf = new PerfOverlaySetup(new() { CycleBindings = [InputBinding.Key(Keys.F9)] });

RootLoop.Run<RootLoadState>(new GlfwVulkanHost(), [new UiSetup(), new EngineShortcutsSetup(), perf, bridge], static root =>
{
    root.Add(new RootFailSafeConfig { Enabled = false });
});
