namespace ArenaRE;

/// <summary>Owns all mutable runtime buffers and state containers shared across gameplay play-state controllers.</summary>
[Level]
public class LevelPlayRuntime(
    LevelPlayBuffers buffers,
    LevelPlayModalBuffers modalBuffers,
    LevelPlayCoreState core,
    LevelPlayModalState modal)
{
    /// <summary>Gets the primary framebuffer, fade, and backdrop snapshot buffers.</summary>
    public LevelPlayBuffers Buffers => buffers;

    /// <summary>Gets the secondary modal pixel buffers, row-146 scratch, and inline editors.</summary>
    public LevelPlayModalBuffers ModalBuffers => modalBuffers;

    /// <summary>Gets the core timing, cursor, latched-input, selection, and load-flag state.</summary>
    public LevelPlayCoreState Core => core;

    /// <summary>Gets the modal dissolve, cursor, rest-transition, and story-event state.</summary>
    public LevelPlayModalState Modal => modal;

    /// <summary>Clears transient modals, latched inputs, and editors at the start of <see cref="LevelPlayState.Load"/>.</summary>
    public void ResetTransientOnLoad(int lowHpRedrawSerial, bool resumeSlowFadeIn)
    {
        core.Selection = default;
        ref var mc = ref modal.ModalCursor;
        mc.ActiveRiddle = null;
        mc.ActiveMessageBox = null;

        modal.RestState.ActiveCampLegality = null;
        modal.RestState.ActiveRestBannerText = null;

        ref var story = ref modal.StoryState;
        story.PendingMainQuestPages = null;
        story.PendingMainQuestPageIndex = 0;
        story.ActiveMainQuestPromptText = null;
        modal.PalaceQuestState.Reset();

        ref var latched = ref core.LatchedInput;
        latched.PendingActorClickPos = null;
        latched.PendingJumpLatched = false;
        latched.PendingRunningJumpLatched = false;
        latched.PendingInteractLatched = false;
        latched.PendingInteractWasMouse = false;
        latched.PendingUiActionLatched = LevelUiAction.None;
        core.ModernInput = default;
        core.ModernHold = default;

        ref var timing = ref core.Timing;
        timing.FrameAccumulatorSeconds = 0.0;
        timing.LastLowHpRedrawSerial = lowHpRedrawSerial;

        ref var cf = ref core.CursorFrame;
        cf.SuppressCursorUntilNextTick = resumeSlowFadeIn;
        cf.BarCursorShown = false;

        ref var cs = ref core.CursorSave;
        cs.LastTickHudErasedBarCursor = false;
        cs.LastTickStatusBarsOverBarCursor = false;
        cs.AwaitingModalMouseRelease = false;

        modal.DissolveFlags.ModalDissolvingOut = false;
        core.LoadFlags.LastRequestedTransition = null;

        modalBuffers.RiddleEdit.Clear();
        modalBuffers.CampHoursEdit.Clear();
    }
}
