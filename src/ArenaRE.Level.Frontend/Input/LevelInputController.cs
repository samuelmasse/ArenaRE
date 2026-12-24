namespace ArenaRE;

/// <summary>Classic 9-zone viewport mouse movement, right-drag weapon swing, right-click inspect, and keyboard controller.</summary>
[Level]
public class LevelInputController(
    RootCanvas canvas,
    RootMouse mouse,
    AppControls controls,
    LevelPlayerMotor motor,
    AppRenderSettings renderSettings)
{
    private LevelInputPointerState pointer = new()
    {
        CursorPos = new(160, 100),
        LastDragCursor = new(160, 100),
        PrevCursorForDelta = new(160, 100),
        RightPressStart = new(160, 100),
        LastInspectCursor = new(160, 73),
        ActiveCursorRegion = -1,
    };
    private LevelInputLatchState latch;
    private LevelInputActionState actions = new() { LastSwingSector = 7 };

    /// <summary>Gets the latest 320x200 classic cursor coordinate.</summary>
    public Vec2i CursorPosition => pointer.CursorPos;

    /// <summary>Gets the unclamped widescreen-extended viewport cursor coordinate (matches <see cref="CursorPosition"/> at 4:3).</summary>
    public Vec2i ViewportCursorPosition => IsModernWidescreenActive ? actions.Widescreen.ViewportPos : pointer.CursorPos;

    /// <summary>Gets whether Modern Renderer + Classic UI is currently running on a wider-than-4:3 viewport.</summary>
    public bool IsModernWidescreenActive =>
        renderSettings != null
        && renderSettings.IsModern
        && !renderSettings.IsModernUiActive
        && actions.Widescreen.IsWidescreen;

    /// <summary>Gets the active <c>ARROWS.CIF</c> viewport region (0..8), or -1 when over the HUD bar.</summary>
    public int ActiveCursorRegion => pointer.ActiveCursorRegion;

    /// <summary>Gets whether the primary mouse button is currently held.</summary>
    public bool IsLeftMouseDown => latch.PrevLeftDown;

    /// <summary>Gets whether the primary mouse button was released on the latest poll.</summary>
    public bool IsLeftMouseReleased => latch.LeftReleased;

    /// <summary>Gets whether the secondary mouse button is currently held.</summary>
    public bool IsRightMouseDown => latch.PrevRightDown;

    /// <summary>Gets the 0..15 directional swing sector computed from the latest right-drag melee gesture.</summary>
    public int LastSwingSector => actions.LastSwingSector;

    /// <summary>Gets the 320x200 viewport cursor coordinate of the most recent <see cref="LevelUiAction.InspectViewport"/> click.</summary>
    public Vec2i LastInspectCursor => pointer.LastInspectCursor;

    /// <summary>Gets the widescreen-extended viewport coordinate of the most recent inspect click.</summary>
    public Vec2i LastInspectViewportCursor =>
        IsModernWidescreenActive ? actions.Widescreen.LastInspectViewportPos : pointer.LastInspectCursor;

    /// <summary>Gets whether the most recent inspect click fell inside the center interact region.</summary>
    public bool LastInspectWasCenterRegion => IsModernWidescreenActive
        ? actions.Widescreen.LastInspectInCenterRegion
        : LevelInputHotkeys.FindViewportRegion(pointer.LastInspectCursor) == 4;

    /// <summary>Gets whether Left or Right Shift was held during the latest poll.</summary>
    public bool IsShiftHeld => actions.ShiftHeld;

    /// <summary>Gets whether the latest interact press originated from a 3D viewport click.</summary>
    public bool LastInteractWasMouseClick => actions.LastInteractWasMouseClick;

    /// <summary>Gets whether the latest UI action originated from a click on the HUD bar.</summary>
    public bool LastUiActionWasHudBarClick => actions.LastUiActionWasHudBarClick;

    /// <summary>Gets whether the latest HUD-bar click was a right-mouse-button release.</summary>
    public bool LastUiActionWasRightRelease => actions.LastUiActionWasRightRelease;

    /// <summary>Converts a horizontal viewport cursor X coordinate into classic-compatible bow/spell aim space.</summary>
    public int ResolveAimCursorX(int viewportCursorX)
    {
        if (!IsModernWidescreenActive)
            return viewportCursorX;

        var angleRad = MathF.Atan2((viewportCursorX - 160f) / 160f, 1f);
        return 159 + (int)MathF.Round(angleRad * (512f / MathF.PI));
    }

    /// <summary>Injects synthetic raw mouse mickeys for deterministic right-drag swings.</summary>
    public void InjectMouseDelta(int dx, int dy) =>
        latch.RawDelta = new(latch.RawDelta.X + dx, latch.RawDelta.Y + dy);

    /// <summary>Clears any active view-center cursor hold without discarding accumulated melee mouse delta.</summary>
    public void ClearViewCenterCursorHold() => actions.Overrides.ViewCenterCursorHold = null;

    /// <summary>Consumes and returns accumulated classic mouse delta since the last weapon-frame step.</summary>
    public (int Dx, int Dy) ConsumeRawMouseDelta()
    {
        actions.Overrides.ViewCenterCursorHold = null;
        var delta = latch.RawDelta;
        latch.RawDelta = default;
        return (delta.X, delta.Y);
    }

    /// <summary>Arms a one-tick view-center cursor restore for the next building-service return to gameplay.</summary>
    public void ArmPostShopViewCursorReset(WorldClock clock) => ArmPostShopViewCursorReset(clock, null);

    /// <summary>Arms a one-tick view-center cursor restore using an optional pre-modal cursor coordinate.</summary>
    public void ArmPostShopViewCursorReset(WorldClock clock, Vec2i? savedPosOverride)
    {
        actions.Overrides.ArmedShopResume = (clock, savedPosOverride);
        actions.Overrides.ViewCenterCursorHold = null;
    }

    /// <summary>Holds a saved classic cursor pose across zero-time frames until the next 3D tick or pointer move.</summary>
    public void HoldCursorUntilNextTick(Vec2i savedPos, int savedRegion, Vec2i rawExitPos)
    {
        var raw = renderSettings is { IsModern: true, IsModernUiActive: false }
            ? rawExitPos : new Vec2i(Math.Clamp(rawExitPos.X, 0, 307), rawExitPos.Y);
        actions.Overrides.ViewCenterCursorHold = (savedPos, savedRegion, raw, false);
        pointer.CursorPos = pointer.PrevCursorForDelta = savedPos;
        pointer.ActiveCursorRegion = savedRegion;
    }

    /// <summary>Restores the active viewport cursor region after a blocking in-frame modal closes.</summary>
    public void RestoreCursorRegion(int region) => pointer.ActiveCursorRegion = region;

    /// <summary>Latches a held mouse button in previous-poll state so the next unpressed poll detects its release.</summary>
    public void LatchPreviousMouseButton(MouseButton button)
    {
        if (button == MouseButton.Left)
        {
            latch.PrevLeftDown = true;
            latch.HoldLeftLatchMode = 1;
        }
        else if (button == MouseButton.Right)
            latch.PrevRightDown = true;
    }

    /// <summary>Latches a held left button after a HUD-bar picker closes without triggering a synthetic click.</summary>
    public void LatchHudPickerReturnLeftButton()
    {
        latch.PrevLeftDown = true;
        latch.HoldLeftLatchMode = 2;
    }

    /// <summary>Clears any active temporary cursor coordinate override.</summary>
    public void ClearPendingCursorOverride() => actions.Overrides.PendingCursorOverride = null;

    /// <summary>Temporarily overrides classic cursor coordinates relative to the current raw window pointer position.</summary>
    public void SetPendingCursorOverrideToCurrentRaw(Vec2i overridePos) =>
        SetPendingCursorOverride(overridePos, AppVulkanPresenter.MapWindowToClassic(mouse.Position, canvas.Size));

    /// <summary>Overrides classic cursor coordinates until the raw pointer leaves <paramref name="rawPosAtOverride"/>.</summary>
    public void SetPendingCursorOverride(Vec2i overridePos, Vec2i rawPosAtOverride) =>
        LevelInputPointerHelper.SetPendingCursorOverride(ref pointer, ref actions, overridePos, rawPosAtOverride);

    /// <summary>Latches currently held physical hotkeys so modal-cancel keys do not re-trigger on return to 3D.</summary>
    public void LatchHeldHotkeys(RootKeyboard? keyboard) =>
        LevelInputHotkeys.LatchHeldHotkeys(controls, keyboard, ref actions.HotkeyLatchedMask);

    /// <summary>Resets transient mouse drag and button latch state when opening a modal or leaving the level.</summary>
    public void ResetTransientState()
    {
        pointer.DragAccumX = 0;
        pointer.DragAccumY = 0;
        pointer.ActiveCursorRegion = -1;
        latch = default;
        actions.Overrides.ViewCenterCursorHold = null;
    }

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(bool allowWorldInput) =>
        Poll(allowWorldInput, false, false, null);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(bool allowWorldInput, bool allowViewportCursor) =>
        Poll(allowWorldInput, allowViewportCursor, false, null);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys with optional UI mouse suppression.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(
        bool allowWorldInput, bool allowViewportCursor, bool blockMouseClicks) =>
        Poll(allowWorldInput, allowViewportCursor, blockMouseClicks, null);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys using optional keyboard state.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(
        bool allowWorldInput, bool allowViewportCursor, bool blockMouseClicks, RootKeyboard? keyboard) =>
        Poll(allowWorldInput, allowViewportCursor, blockMouseClicks, keyboard, true);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys for the current render or logic tick.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(
        bool allowWorldInput, bool allowViewportCursor, bool blockMouseClicks, RootKeyboard? keyboard, bool willStepTick)
    {
        UpdateCursorAndDelta(allowWorldInput, allowViewportCursor, willStepTick);

        if (willStepTick && (allowWorldInput || allowViewportCursor))
            LevelInputHotkeys.ReleaseUnheldHotkeys(controls, keyboard, ref actions.HotkeyLatchedMask);

        var leftDown = !blockMouseClicks && mouse.IsMainDown();
        var rightDown = !blockMouseClicks && mouse.IsSecondaryDown();
        var (leftReleased, heldLatchMode) = LevelInputPointerHelper.StepLeftButtonLatch(
            ref latch, leftDown, allowWorldInput, willStepTick);
        var rightPressed = rightDown && !latch.PrevRightDown;
        var rightReleased = latch.PrevRightDown && !rightDown;
        var bothDown = leftDown && rightDown;
        latch.PrevRightDown = rightDown;
        latch.LeftReleased = leftReleased;

        if (!allowWorldInput)
            return PollBlockedWorldInput(allowViewportCursor, keyboard, leftDown, willStepTick);

        if (rightPressed)
        {
            pointer.RightPressStart = ViewportCursorPosition;
            latch.RightDraggedAsSwing = false;
        }

        var movement = PollMovementAndInteract(keyboard, leftDown, leftReleased && heldLatchMode < 2, bothDown);
        var swingTriggered = LevelInputPointerHelper.PollRightDragSwing(
            ref pointer, ref latch, ref actions, ViewportCursorPosition,
            motor.IsWeaponDrawn, rightDown, motor.Feedback.WeaponSwingFrame);

        if (swingTriggered)
            latch.RightDraggedAsSwing = true;

        var action = PollHotkeysAndMouse(keyboard, leftReleased && heldLatchMode < 2, rightReleased, swingTriggered, willStepTick);
        return (movement, action);
    }

    private (LevelControlInput Movement, LevelUiAction Action) PollBlockedWorldInput(
        bool allowViewportCursor, RootKeyboard? keyboard, bool leftDown, bool willStepTick)
    {
        ClearRightDrag();

        if (!allowViewportCursor)
            return (default, LevelUiAction.None);

        var forward = 0f;
        var strafe = 0f;
        var turn = 0f;
        var keyMoveActive = !leftDown && PollKeyboardMovement(keyboard, ref forward, ref strafe, ref turn);
        var isCoasting = !keyMoveActive && LevelInputPointerHelper.TryApplyCoastingMovement(
            in pointer, in actions, IsModernWidescreenActive, motor.Physics.WalkAccel, ref forward, ref strafe);
        actions.LastUiActionWasHudBarClick = false;
        actions.LastUiActionWasRightRelease = false;
        var restHotkey = LevelInputHotkeys.PollHotkeys(controls, keyboard, ref actions.HotkeyLatchedMask, willStepTick);
        return (new(new(forward, strafe, turn, -1, false, false, false, false, isCoasting), false), restHotkey);
    }

    private void UpdateCursorAndDelta(bool allowWorldInput, bool allowViewportCursor, bool willStepTick)
    {
        actions.Overrides.ArmedShopResume = null;
        var useModernMap = renderSettings != null && renderSettings.IsModern && !renderSettings.IsModernUiActive;
        var mapped = useModernMap
            ? AppVulkanPresenter.MapWindowToModernClassic(mouse.Position, canvas.Size)
            : default;
        var rawPos = useModernMap
            ? mapped.ClassicPos
            : AppVulkanPresenter.MapWindowToClassic(mouse.Position, canvas.Size);

        if (!useModernMap)
            rawPos = new(Math.Clamp(rawPos.X, 0, 307), rawPos.Y);
        var secondaryHeldForDelta = latch.HasPrevCursor && latch.PrevRightDown && mouse.IsSecondaryDown();
        LevelInputPointerHelper.UpdateCursorAndDelta(
            ref pointer, ref latch, ref actions, rawPos, mapped, useModernMap,
            secondaryHeldForDelta, allowWorldInput || allowViewportCursor, willStepTick);
    }

    private void ClearRightDrag()
    {
        latch.RightDragActive = false;
        latch.RightDraggedAsSwing = false;
        pointer.DragAccumX = 0;
        pointer.DragAccumY = 0;
    }

    private LevelControlInput PollMovementAndInteract(RootKeyboard? keyboard, bool leftDown, bool leftReleased, bool bothDown)
    {
        var forward = 0f;
        var strafe = 0f;
        var turn = 0f;
        var jump = false;
        var runningJump = false;
        var interact = false;
        var isCoasting = false;
        actions.LastInteractWasMouseClick = false;
        actions.ShiftHeld = controls.RunModifier.IsDown;

        if (pointer.ActiveCursorRegion >= 0 && controls.Jump.IsDown)
        {
            jump = true;
            runningJump = actions.ShiftHeld;
        }

        var keyMoveActive = !leftDown && PollKeyboardMovement(keyboard, ref forward, ref strafe, ref turn);

        if (!keyMoveActive)
        {
            LevelInputPointerHelper.ApplyViewportMouseMovement(
                in pointer, ref actions, IsModernWidescreenActive, motor.Physics.WalkAccel,
                leftDown, leftReleased, ref forward, ref strafe, ref turn, out interact, out isCoasting);
        }

        if (!motor.IsWeaponDrawn && bothDown && pointer.ActiveCursorRegion >= 0)
        {
            jump = true;
            runningJump = actions.ShiftHeld;
        }

        return new(new(forward, strafe, turn, -1, false, false, jump, runningJump, isCoasting), interact);
    }

    private bool PollKeyboardMovement(RootKeyboard? keyboard, ref float forward, ref float strafe, ref float turn)
    {
        var ctrlHeld = controls.StrafeOn.IsDown;
        var keyMoveActive = false;
        var contextActive = controls.GameplayContext.IsActive;
        var moveForward = LevelInputHotkeys.ReadAxisWithPriority(controls.MoveForward, contextActive, keyboard, true);
        if (moveForward != 0f) { forward += moveForward; keyMoveActive = true; }
        var turnVal = LevelInputHotkeys.ReadAxisWithPriority(controls.Turn, contextActive, keyboard, false);
        if (turnVal != 0f)
        {
            if (ctrlHeld) strafe += turnVal;
            else turn += turnVal;
            keyMoveActive = true;
        }
        return keyMoveActive;
    }

    private LevelUiAction PollHotkeysAndMouse(
        RootKeyboard? keyboard, bool leftReleased, bool rightReleased, bool swingTriggered, bool willStepTick)
    {
        actions.LastUiActionWasHudBarClick = false;
        actions.LastUiActionWasRightRelease = false;
        var hotkey = LevelInputHotkeys.PollHotkeys(controls, keyboard, ref actions.HotkeyLatchedMask, willStepTick);
        if (hotkey == LevelUiAction.CastSpell && rightReleased && renderSettings is not { IsModernUiActive: true })
            return LevelUiAction.RecastLastSpell;
        if (hotkey != LevelUiAction.None) return hotkey;
        if (swingTriggered) return LevelUiAction.AttackSwing;
        return LevelInputPointerHelper.PollMouseUiAction(
            ref pointer, in latch, ref actions, ViewportCursorPosition,
            IsModernWidescreenActive, motor.IsWeaponDrawn, leftReleased, rightReleased);
    }
}
