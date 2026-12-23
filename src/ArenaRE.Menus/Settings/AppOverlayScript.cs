namespace ArenaRE;

/// <summary>Coordinates perf telemetry, Classic/Modern input contexts, global hotkeys, and the F10 Display Settings modal.</summary>
[App]
public class AppOverlayScript(
    RootState rootState,
    RootUi ui,
    RootPerf perf,
    RootScripts scripts,
    AppAudio audio,
    AppControls controls,
    AppModernControls modernControls,
    AppRenderSettings renderSettings,
    AppOverlayInput overlayInput,
    AppPerfSection perfSection,
    AppDisplaySettingsController displaySettings,
    AppModernUiHost modernUi) : Script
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
        modernUi.Unload();
        displaySettings.Close();
        perf.RemoveSection(perfSection);
        leases.DisposeAll();
        overlayInput.Reset();
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        var current = rootState.Current;

        if (current is not (LevelPlayState or VisionState or EndingSequenceState))
            audio.StepAudio(delta);

        var isTextEntry = current is ITextEntryScreen textScreen && textScreen.IsTextEntryActive;
        var canUseHotkeys = !perf.IsCapturingInput && !displaySettings.IsEditing && !isTextEntry;
        var isActive3DGameplay = IsActive3DGameplay(current) && canUseHotkeys && !displaySettings.IsOpen;

        if (canUseHotkeys && controls.ToggleRenderer.WasPressed)
            renderSettings.ToggleRenderMode();

        if (canUseHotkeys && controls.ToggleUiMode.WasPressed)
            renderSettings.ToggleUiMode();

        if (canUseHotkeys && (!isActive3DGameplay || renderSettings.IsModernUiActive) && controls.ToggleMusicBackend.WasPressed)
            audio.ToggleMusicBackend();

        if (canUseHotkeys
            && controls.ToggleDisplaySettings.WasPressed
            && (displaySettings.IsOpen || CanOpenDisplaySettings(current)))
        {
            if (renderSettings.IsModernUiActive && !displaySettings.IsOpen)
                modernUi.ToggleDisplayAudioOverlay();
            else displaySettings.Toggle();
        }
        else displaySettings.Update();

        SyncContexts();
        overlayInput.Update(
            perf.IsCapturingInput || displaySettings.IsOpen,
            ui.Mouse.Hovered != default,
            displaySettings.IsOpen);
        modernUi.Update(delta);
        SyncContexts();
    }

    /// <inheritdoc />
    public override void Frame(double delta)
    {
        modernUi.SyncAfterStateUpdate(delta);
        SyncContexts();
    }

    private void SyncContexts()
    {
        var current = rootState.Current;
        var isTextEntry = current is ITextEntryScreen textScreen && textScreen.IsTextEntryActive;
        var suppressShortcuts = isTextEntry || displaySettings.IsEditing;
        var modalOpen = displaySettings.IsOpen;
        var isModern = renderSettings.IsModernUiActive;
        var modernModal = isModern && modernUi.IsModalCapturingInput;
        var gameplayActive = !modalOpen && !modernModal && IsActive3DGameplay(current, !isModern);
        var automapActive = !modalOpen && !modernModal && current is AutomapState;
        var menuActive = !modalOpen && (modernModal || (!gameplayActive && !automapActive));

        SyncLease(ref leases.TextEntry, controls.Actions.TextEntryContext, suppressShortcuts);
        SyncLease(ref leases.OverlayModal, controls.OverlayModalContext, modalOpen);
        SyncLease(ref leases.Gameplay, controls.GameplayContext, !isModern && gameplayActive);
        SyncLease(ref leases.Automap, controls.AutomapContext, !isModern && automapActive);
        SyncLease(ref leases.Menu, controls.MenuContext, (!isModern || !modernUi.IsOwningScreen) && menuActive);
        SyncLease(ref leases.ModernGameplay, modernControls.GameplayContext, isModern && gameplayActive);
        SyncLease(ref leases.ModernAutomap, modernControls.AutomapContext, isModern && automapActive);
        SyncLease(ref leases.ModernMenu, modernControls.MenuContext, isModern && (menuActive || automapActive));
    }

    private static bool IsActive3DGameplay(State state) => IsActive3DGameplay(state, false);

    private static bool IsActive3DGameplay(State state, bool allowFieldRest) =>
        state is LevelPlayState play
        && play.CurrentModal == ActivePlayModal.None
        && (allowFieldRest || !play.IsFieldResting)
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
        public InputContextLease ModernGameplay;
        public InputContextLease ModernAutomap;
        public InputContextLease ModernMenu;

        public void DisposeAll()
        {
            TextEntry.Dispose();
            OverlayModal.Dispose();
            Gameplay.Dispose();
            Automap.Dispose();
            Menu.Dispose();
            ModernGameplay.Dispose();
            ModernAutomap.Dispose();
            ModernMenu.Dispose();
        }
    }
}
