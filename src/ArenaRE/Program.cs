RootLoop.Run<RootLoadState>(
    new GlfwVulkanHost(),
    new UiSetup(),
    new PerfOverlaySetup(new PerfOverlayOptions { CycleKey = Keys.F9, HotkeyLabel = "F9" }),
    new WindowConfigSetup(new AppUserPaths().WindowPlacementPath));
