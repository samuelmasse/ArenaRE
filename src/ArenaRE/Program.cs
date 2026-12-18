var userPaths = new GameUserPaths("ArenaRE");

RootLoop.Run<RootLoadState>(
    new GlfwVulkanHost(),
    new UiSetup(),
    new EngineShortcutsSetup(),
    new PerfOverlaySetup(new() { CycleBindings = [InputBinding.Key(Keys.F9)] }),
    new WindowConfigSetup(userPaths.WindowConfigPath),
    new InputConfigSetup(userPaths.ControlsConfigPath));
