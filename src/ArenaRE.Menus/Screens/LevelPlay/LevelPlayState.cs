namespace ArenaRE;

/// <summary>Active 3D gameplay state coordinating lifecycle, fixed-step ticks, modal overlays, and presentation.</summary>
[Level]
public class LevelPlayState(
    AppAudio audio,
    AppMenuHost menuHost,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayLifecycleController lifecycleController,
    LevelPlayFrameRunner frameRunner,
    LevelPlayModalDispatcher modalDispatcher) : State, ITextEntryScreen
{
    /// <inheritdoc />
    public bool IsTextEntryActive =>
        runtime.Core.Selection.Modal == ActivePlayModal.RiddlePrompt
        || runtime.Core.Selection.Modal == ActivePlayModal.CampHoursPrompt;

    /// <summary>Gets whether real-time field camping is currently active.</summary>
    public bool IsFieldResting => sim.ClockAndRest.IsResting;

    /// <summary>Gets the active modal overlay kind.</summary>
    public ActivePlayModal CurrentModal => runtime.Core.Selection.Modal;

    /// <summary>Gets the active world session for read-only HUD and Modern UI screen binding.</summary>
    public WorldSession Session => lifecycleController.Session;

    /// <summary>Gets the live level simulation hub.</summary>
    public LevelPlaySimulationHub Sim => sim;

    /// <summary>Gets the live level play runtime state.</summary>
    public LevelPlayRuntime Runtime => runtime;

    /// <summary>Gets the level play render helper.</summary>
    public LevelPlayRenderHelper RenderHelper => renderHelper;

    /// <summary>Gets the level play modal dispatcher.</summary>
    public LevelPlayModalDispatcher ModalDispatcher => modalDispatcher;

    /// <summary>Gets the most recent level transition requested during this level session.</summary>
    public LevelTransitionRequest? LastRequestedTransition => runtime.Core.LoadFlags.LastRequestedTransition;

    /// <summary>Gets whether a tavern bedroom rest transition is running before the wake-up modal opens.</summary>
    public bool IsTavernRestPending => runtime.Modal.RestState.PendingTavernRestStepsRemaining > 0;

    /// <summary>Gets whether a modal pixel dissolve animation (IN or OUT) is currently running.</summary>
    public bool IsModalDissolving => menuHost.Dissolve.IsActive;

    /// <summary>Gets whether a palette fade-in or fade-out transition is currently active.</summary>
    public bool IsFading => runtime.Buffers.Fade.IsFading;

    /// <summary>Gets whether the level is currently fading out to black or holding black prior to a transition.</summary>
    public bool IsFadingOut => runtime.Buffers.Fade.IsFadingOut;

    /// <summary>Gets the current classic weapon animation frame (<c>0</c>=sheathed, <c>30..32</c>=ready, <c>0..29</c>=swing).</summary>
    public int DosWeaponFrame => runtime.Core.Timing.DosWeaponFrame;

    /// <summary>Gets the active message-box text if <see cref="CurrentModal"/> is <see cref="ActivePlayModal.MessageBox"/>.</summary>
    public string? ActiveMessageBoxText => runtime.Modal.ModalCursor.ActiveMessageBox?.Text;

    /// <summary>Gets whether a deferred actor/object sprite click is queued for the next frame.</summary>
    public bool HasPendingActorClick => runtime.Core.LatchedInput.PendingActorClickPos.HasValue;

    /// <summary>Gets whether the most recent gameplay tick suppressed the software viewport cursor.</summary>
    public bool LastTickSuppressViewportCursor => runtime.Core.CursorFrame.LastTickSuppressViewportCursor;

    /// <summary>Gets whether the player died before <c>present_screen</c> on the current tick.</summary>
    public bool DiedBeforePresent => runtime.Core.Timing.DiedBeforePresent;

    /// <summary>Gets or sets whether the next <see cref="Load"/> skips area-arrival music.</summary>
    public bool SkipAreaArrivalMusicOnNextLoad
    {
        get => runtime.Core.LoadFlags.SkipAreaArrivalMusicOnNextLoad;
        set => runtime.Core.LoadFlags.SkipAreaArrivalMusicOnNextLoad = value;
    }

    /// <summary>Gets or sets whether the next <see cref="Load"/> skips the black palette fade-in.</summary>
    public bool SkipFadeInOnNextLoad
    {
        get => runtime.Core.LoadFlags.SkipFadeInOnNextLoad;
        set => runtime.Core.LoadFlags.SkipFadeInOnNextLoad = value;
    }

    /// <summary>Gets or sets whether the next <see cref="Load"/> performs a 12-step restore fade-in over preserved pixels.</summary>
    public bool UseSlowFadeInOnNextLoad
    {
        get => runtime.Core.LoadFlags.UseSlowFadeInOnNextLoad;
        set => runtime.Core.LoadFlags.UseSlowFadeInOnNextLoad = value;
    }

    /// <summary>Queues a gameplay UI action (such as a Modern HUD dock click or radial wheel selection) for the next tick.</summary>
    public void EnqueueModernUiAction(LevelUiAction action)
    {
        if (action != LevelUiAction.None)
            runtime.Core.LatchedInput.PendingUiActionLatched = action;
    }

    /// <summary>Forces any active initial fade-in to complete immediately when restoring a checkpoint.</summary>
    public void FinishInitialFade() => renderHelper.FinishInitialFade();

    /// <summary>Begins the 3-retrace split-DAC palette upload before frame 0 presents.</summary>
    public void StartSplitPaletteUpload(bool clearFullScreen) => renderHelper.StartSplitPaletteUpload(clearFullScreen);

    /// <summary>Marks the current framebuffer pixels as already rendered after restoring a checkpoint.</summary>
    public void AdoptCurrentFramebufferAsRendered() => renderHelper.AdoptCurrentFramebufferAsRendered();

    /// <summary>Restores classic weapon frame state when resuming from a checkpoint or area transition.</summary>
    public void RestoreWeaponState(int weaponFrame, bool swinging) => renderHelper.RestoreWeaponState(weaponFrame, swinging);

    /// <inheritdoc />
    public override void Load() => lifecycleController.Load();

    /// <inheritdoc />
    public override void Unload() => lifecycleController.Unload();

    /// <inheritdoc />
    public override void Update(double delta)
    {
        audio.StepAudio(delta);

        if (menuHost.IsDisplaySettingsOpen)
            return;

        var fade = runtime.Buffers.Fade;
        var wasFading = fade.IsFading || fade.IsFadingOut;
        fade.Update(delta);

        if (wasFading || fade.IsFading || fade.IsFadingOut)
            return;

        if (menuHost.Dissolve.IsActive)
        {
            modalDispatcher.StepDissolve(delta);
            return;
        }

        if (runtime.Core.Selection.Modal != ActivePlayModal.None)
        {
            modalDispatcher.StepActiveModal(frameRunner.TryResolvePostPickerActorClick);
            return;
        }

        if (menuHost.Overlay.IsModernUiModalOpen)
            return;

        frameRunner.StepGameplayInputAndTicks(delta);
    }

    /// <inheritdoc />
    public override void Render() => renderHelper.RenderMainFrame();
}
