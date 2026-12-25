namespace ArenaRE;

/// <summary>Polls classic and Modern gameplay inputs, latches edge triggers, and consumes per-tick input state.</summary>
[Level]
public class LevelPlayInputPoller(
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper)
{
    private const double TickEpsilon = 1e-9;

    /// <summary>Computes the fixed tick duration in seconds accounting for classic frame-delay settings.</summary>
    public double ResolveStepSeconds()
    {
        var menuHost = renderHelper.MenuHost;
        var frameDelay = menuHost.IsModernUiActive ? 0 : menuHost.RenderSettings.FrameDelay;
        return LevelSimulation.SecondsPerGameFrame + frameDelay * WorldClock.SecondsPerPitTick;
    }

    /// <summary>Returns whether a latched Modern UI action should advance immediately without waiting for accumulator rollover.</summary>
    public bool IsInstantModernUiAction(LevelUiAction action) => action is LevelUiAction.OptionsMenu
        or LevelUiAction.CharacterSheet or LevelUiAction.Automap or LevelUiAction.Logbook or LevelUiAction.WorldMap
        or LevelUiAction.StatusBox or LevelUiAction.CastSpell or LevelUiAction.UseItem or LevelUiAction.CampRest;

    /// <summary>Polls gameplay inputs for <paramref name="delta"/>, latches edge triggers, and returns continuous movement.</summary>
    public LevelControlInput PollAndLatch(double delta, double stepSeconds, out bool hasModernInput)
    {
        var menuHost = renderHelper.MenuHost;
        var overlayCapturing = menuHost.IsOverlayCapturingInput;

        if (!overlayCapturing)
            PollFieldRestInterruptKeys();

        var isResting = sim.ClockAndRest.IsResting;
        hasModernInput = runtime.Core.ModernInput.HasOverride;
        var nextAccumulator = Math.Min(
            runtime.Core.Timing.FrameAccumulatorSeconds + Math.Max(0.0, delta),
            stepSeconds * 4.0);
        var willStepTick = nextAccumulator + TickEpsilon >= stepSeconds;
        var (movement, action) = hasModernInput
            ? ConsumeModernGameplayInput(isResting, overlayCapturing)
            : renderHelper.RenderHub.Input.Poll(
                allowWorldInput: !isResting && !overlayCapturing,
                allowViewportCursor: isResting && !overlayCapturing,
                blockMouseClicks: !menuHost.CanAcceptRawClick,
                keyboard: menuHost.Keyboard,
                willStepTick: willStepTick);
        LatchEdgeTriggeredInputs(in movement, action);
        ResetSaveLoadInitialCursorSuppressIfNeeded();
        return movement;
    }

    /// <summary>Snapshots and clears latched per-tick inputs, cursor-suppression bits, and Modern VRAM holds.</summary>
    public PlayLatchedInputState ConsumeLatchedTickInputs()
    {
        ref var latched = ref runtime.Core.LatchedInput;
        var snapshot = latched;
        latched.PendingJumpLatched = false;
        latched.PendingRunningJumpLatched = false;
        latched.PendingInteractLatched = false;
        latched.PendingInteractWasMouse = false;
        latched.PendingUiActionLatched = LevelUiAction.None;
        latched.PendingUiActionFromHudBar = false;
        latched.PendingRightReleaseCancel = false;
        latched.PendingActorClickPos = null;
        var prevUntilNextBit = runtime.Core.CursorFrame.SuppressCursorUntilNextTick ? (byte)1 : (byte)0;
        runtime.Core.CursorSave.PrevTickCursorSuppressMask =
            (byte)((runtime.Core.CursorSave.PrevTickCursorSuppressMask & ~1) | prevUntilNextBit);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
        ref var hold = ref runtime.Core.ModernHold;
        hold.PrevTickHoldMask = (byte)((hold.HoldOpaqueVramUntilNextTick ? 1 : 0)
            | (hold.HoldModalOverlayUntilNextTick ? 2 : 0));
        hold.HoldOpaqueVramUntilNextTick = false;
        hold.HoldOpaqueVramDuringModal = false;
        hold.HoldModalOverlayUntilNextTick = false;
        hold.HoldBlankViewportWithOverlaysUntilNextTick = false;
        hold.SuppressLiveOverlaysDuringModal = false;
        hold.IsRawDrawPageFadeIn = false;
        return snapshot;
    }

    private void PollFieldRestInterruptKeys()
    {
        if (!sim.ClockAndRest.IsResting)
            return;

        var menuHost = renderHelper.MenuHost;
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;

        if (menuHost.CanAcceptRawClick && (mouse.IsMainPressed() || mouse.IsSecondaryPressed()))
            runtime.Modal.RestState.ActiveFieldRestInterruptRequested = true;
        else if (menuHost.IsModernUiActive && (controls.MenuAdvance.WasPressed || controls.MenuCancel.WasPressed))
            runtime.Modal.RestState.ActiveFieldRestInterruptRequested = true;
    }

    private void LatchEdgeTriggeredInputs(in LevelControlInput movement, LevelUiAction action)
    {
        ref var latched = ref runtime.Core.LatchedInput;

        if (movement.JumpPressed)
        {
            latched.PendingJumpLatched = true;
            latched.PendingRunningJumpLatched |= movement.RunningJump;
        }

        if (movement.InteractPressed)
        {
            var input = renderHelper.RenderHub.Input;
            latched.PendingInteractLatched = true;
            latched.PendingInteractWasMouse = input.LastInteractWasMouseClick;
            latched.PendingInteractCursor = input.ViewportCursorPosition;
        }

        if (renderHelper.RenderHub.Input.LastUiActionWasRightRelease)
            latched.PendingRightReleaseCancel = true;

        if (action != LevelUiAction.None && action != LevelUiAction.AttackSwing)
        {
            latched.PendingUiActionLatched = action;
            latched.PendingUiActionFromHudBar = renderHelper.RenderHub.Input.LastUiActionWasHudBarClick;
        }
    }

    private void ResetSaveLoadInitialCursorSuppressIfNeeded()
    {
        if (!sim.Grid.Meta.IsLoadedFromSave
            || sim.Motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics)
            || runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick
            || !runtime.Core.CursorFrame.SuppressCursorUntilNextTick)
        {
            return;
        }

        var prevUntilNextBit = runtime.Core.CursorFrame.SuppressCursorUntilNextTick ? (byte)1 : (byte)0;
        runtime.Core.CursorSave.PrevTickCursorSuppressMask =
            (byte)((runtime.Core.CursorSave.PrevTickCursorSuppressMask & ~1) | prevUntilNextBit);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = false;
    }

    private (LevelControlInput Movement, LevelUiAction Action) ConsumeModernGameplayInput(bool isResting, bool overlayCapturing)
    {
        ref var modern = ref runtime.Core.ModernInput;

        if (isResting || overlayCapturing)
            return (default, LevelUiAction.None);

        var movement = modern.Movement;
        var action = modern.Action;
        modern.Action = LevelUiAction.None;

        if (modern.PendingSwingDx != 0 || modern.PendingSwingDy != 0)
        {
            renderHelper.RenderHub.Input.InjectMouseDelta(modern.PendingSwingDx, modern.PendingSwingDy);
            modern.PendingSwingDx = 0;
            modern.PendingSwingDy = 0;
        }

        return (movement, action);
    }
}
