var bridge = new BridgeSetup("ArenaRE");
var perf = new PerfOverlaySetup(new() { CycleBindings = [InputBinding.Key(Keys.F9)] });

RootLoop.Run<RootLoadState>(new GlfwVulkanHost(), [new UiSetup(), new EngineShortcutsSetup(), perf, bridge], static root =>
{
    root.Add(new RootFailSafeConfig { Enabled = false });
});
