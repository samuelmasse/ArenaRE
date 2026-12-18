var bridge = new BridgeSetup("ArenaRE");
var perf = new PerfOverlaySetup(new PerfOverlayOptions { CycleKey = Keys.F9, HotkeyLabel = "F9" });

RootLoop.Run<RootLoadState>(new GlfwVulkanHost(), [new UiSetup(), perf, bridge], static root =>
{
    root.Add(new RootFailSafeConfig { Enabled = false });
});
