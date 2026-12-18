namespace ArenaRE;

/// <summary>Coordinates perf telemetry, input contexts, global hotkeys, and the F10 Display Settings modal.</summary>
[App]
public class AppOverlayScript(
    RootState rootState,
    RootUi ui,
    RootPerf perf,
    RootScripts scripts,
    AppAudio audio,
    AppControls controls,
    AppRenderSettings renderSettings,
    AppOverlayInput overlayInput,
    AppPerfSection perfSection,
    AppDisplaySettingsController displaySettings) : Script
{
    private ContextLeases leases;

    /// <inheritdoc />
    public override float Order => 10f;

    /// <summary>Registers this overlay script with the engine root script scheduler.</summary>
    public void Attach() => scripts.Add(this);

    /// <summary>Unregisters this overlay script from the engine root script scheduler.</summary>
    public void Detach() => scripts.Remove(this);

    /// <inheritdoc />
    public override void Load()
    {
        perf.AddSection(perfSection);
        SyncContexts();
    }

    /// <inheritdoc />
    public override void Unload()
    {
        displaySettings.Close();
        perf.RemoveSection(perfSection);
        leases.DisposeAll();
        overlayInput.Reset();
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        var current = rootState.Current;
        var isTextEntry = current is ITextEntryScreen textScreen && textScreen.IsTextEntryActive;
        var canUseHotkeys = !perf.IsCapturingInput && !displaySettings.IsEditing && !isTextEntry;
        var isActive3DGameplay = IsActive3DGameplay(current) && canUseHotkeys && !displaySettings.IsOpen;

        if (canUseHotkeys && controls.ToggleRenderer.WasPressed)
            renderSettings.ToggleRenderMode();

        if (canUseHotkeys && !isActive3DGameplay && controls.ToggleMusicBackend.WasPressed)
            audio.ToggleMusicBackend();

        if (canUseHotkeys
            && controls.ToggleDisplaySettings.WasPressed
            && (displaySettings.IsOpen || CanOpenDisplaySettings(current)))
        {
            displaySettings.Toggle();
        }
        else displaySettings.Update();

        SyncContexts();
        overlayInput.Update(
            perf.IsCapturingInput || displaySettings.IsOpen,
            ui.Mouse.Hovered != default,
            displaySettings.IsOpen);
    }

    /// <inheritdoc />
    public override void Frame(double delta) => SyncContexts();

    private void SyncContexts()
    {
        var current = rootState.Current;
        var isTextEntry = current is ITextEntryScreen textScreen && textScreen.IsTextEntryActive;
        var suppressShortcuts = isTextEntry || displaySettings.IsEditing;
        var modalOpen = displaySettings.IsOpen;
        var gameplayActive = !modalOpen && IsActive3DGameplay(current);
        var automapActive = !modalOpen && current is AutomapState;
        var menuActive = !modalOpen && !gameplayActive && !automapActive;

        SyncLease(ref leases.TextEntry, controls.Actions.TextEntryContext, suppressShortcuts);
        SyncLease(ref leases.OverlayModal, controls.OverlayModalContext, modalOpen);
        SyncLease(ref leases.Gameplay, controls.GameplayContext, gameplayActive);
        SyncLease(ref leases.Automap, controls.AutomapContext, automapActive);
        SyncLease(ref leases.Menu, controls.MenuContext, menuActive);
    }

    private static bool IsActive3DGameplay(State state) =>
        state is LevelPlayState play
        && play.CurrentModal == ActivePlayModal.None
        && !play.IsFieldResting
        && !play.IsModalDissolving;

    private static void SyncLease(ref InputContextLease lease, InputContext context, bool shouldBeActive)
    {
        if (shouldBeActive && !lease.IsActive)
            lease = context.Acquire();
        else if (!shouldBeActive && lease.IsActive)
            lease.Dispose();
    }

    private static bool CanOpenDisplaySettings(State state) =>
        state is TitleMenuState or LevelPlayState or MissingGameFilesState;

    private struct ContextLeases
    {
        public InputContextLease TextEntry;
        public InputContextLease OverlayModal;
        public InputContextLease Gameplay;
        public InputContextLease Automap;
        public InputContextLease Menu;

        public void DisposeAll()
        {
            TextEntry.Dispose();
            OverlayModal.Dispose();
            Gameplay.Dispose();
            Automap.Dispose();
            Menu.Dispose();
        }
    }
}
