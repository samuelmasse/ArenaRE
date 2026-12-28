namespace ArenaRE;

/// <summary>Coordinates perf telemetry, Classic/Modern input contexts, global hotkeys, and Modern UI overlay updates.</summary>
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
        var canUseHotkeys = !perf.IsCapturingInput && !isTextEntry;
        var isActive3DGameplay = IsActive3DGameplay(current) && canUseHotkeys;

        if (canUseHotkeys && controls.ToggleRenderer.WasPressed)
            renderSettings.ToggleRenderMode();

        if (canUseHotkeys && controls.ToggleUiMode.WasPressed)
            renderSettings.ToggleUiMode();

        if (canUseHotkeys && (!isActive3DGameplay || renderSettings.IsModernUiActive) && controls.ToggleMusicBackend.WasPressed)
            audio.ToggleMusicBackend();

        SyncContexts();
        overlayInput.Update(perf.IsCapturingInput, ui.Mouse.Hovered != default);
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
        var isModern = renderSettings.IsModernUiActive;
        var modernModal = isModern && modernUi.IsModalCapturingInput;
        var gameplayActive = !modernModal && IsActive3DGameplay(current, !isModern);
        var automapActive = !modernModal && current is AutomapState;
        var menuActive = modernModal || (!gameplayActive && !automapActive);

        SyncLease(ref leases.TextEntry, controls.Actions.TextEntryContext, isTextEntry);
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

    private struct ContextLeases
    {
        public InputContextLease TextEntry;
        public InputContextLease Gameplay;
        public InputContextLease Automap;
        public InputContextLease Menu;
        public InputContextLease ModernGameplay;
        public InputContextLease ModernAutomap;
        public InputContextLease ModernMenu;

        public void DisposeAll()
        {
            TextEntry.Dispose();
            Gameplay.Dispose();
            Automap.Dispose();
            Menu.Dispose();
            ModernGameplay.Dispose();
            ModernAutomap.Dispose();
            ModernMenu.Dispose();
        }
    }
}
