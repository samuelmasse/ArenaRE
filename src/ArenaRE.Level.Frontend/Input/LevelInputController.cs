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
    private const int SwingDragThresholdPx = 10;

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

    /// <summary>Converts a horizontal viewport cursor X coordinate into classic-compatible bow/spell aim space.</summary>
    public int ResolveAimCursorX(int viewportCursorX)
    {
        if (!IsModernWidescreenActive)
            return viewportCursorX;

        var angleRad = MathF.Atan2((viewportCursorX - 160f) / 160f, 1f);
        return 159 + (int)MathF.Round(angleRad * (512f / MathF.PI));
    }

    /// <summary>Gets whether Left or Right Shift was held during the latest poll.</summary>
    public bool IsShiftHeld => actions.ShiftHeld;

    /// <summary>Gets whether the latest interact press originated from a 3D viewport click.</summary>
    public bool LastInteractWasMouseClick => actions.LastInteractWasMouseClick;

    /// <summary>Gets whether the latest UI action originated from a click on the HUD bar.</summary>
    public bool LastUiActionWasHudBarClick => actions.LastUiActionWasHudBarClick;

    /// <summary>Injects synthetic raw mouse mickeys for deterministic right-drag swings.</summary>
    public void InjectMouseDelta(int dx, int dy) =>
        latch.RawDelta = new(latch.RawDelta.X + dx, latch.RawDelta.Y + dy);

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

    /// <summary>
    /// Latches a held left button after a HUD-bar picker closes so motor release checks see it without firing
    /// a synthetic HUD or viewport interact click on the next world tick.
    /// </summary>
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

    /// <summary>Temporarily overrides classic cursor coordinates until the raw pointer moves away from <paramref name="rawPosAtOverride"/>.</summary>
    public void SetPendingCursorOverride(Vec2i overridePos, Vec2i rawPosAtOverride)
    {
        if (actions.Overrides.ArmedShopResume is { } armed)
        {
            actions.Overrides.ArmedShopResume = null;
            var savedPos = armed.SavedPos ?? pointer.CursorPos;
            var savedRegion = savedPos.Y < LevelClassicHudRenderer.HudTopY
                ? LevelInputHotkeys.FindViewportRegion(savedPos)
                : -1;
            actions.Overrides.ViewCenterCursorHold = (savedPos, savedRegion, rawPosAtOverride, overridePos.Y < LevelClassicHudRenderer.HudTopY);
            pointer.CursorPos = savedPos;
            pointer.PrevCursorForDelta = savedPos;
            pointer.ActiveCursorRegion = savedRegion;
            actions.Overrides.PendingCursorOverride = overridePos != rawPosAtOverride ? (overridePos, rawPosAtOverride) : null;
            return;
        }

        actions.Overrides.PendingCursorOverride = (overridePos, rawPosAtOverride);
        pointer.CursorPos = overridePos;
        pointer.PrevCursorForDelta = overridePos;
    }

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
        bool allowWorldInput,
        bool allowViewportCursor,
        bool blockMouseClicks) =>
        Poll(allowWorldInput, allowViewportCursor, blockMouseClicks, null);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys using optional physical keyboard state.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(
        bool allowWorldInput,
        bool allowViewportCursor,
        bool blockMouseClicks,
        RootKeyboard? keyboard) =>
        Poll(allowWorldInput, allowViewportCursor, blockMouseClicks, keyboard, true);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys for the current render or logic tick.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(
        bool allowWorldInput,
        bool allowViewportCursor,
        bool blockMouseClicks,
        RootKeyboard? keyboard,
        bool willStepTick)
    {
        UpdateCursorAndDelta(allowWorldInput, allowViewportCursor, willStepTick);
        LevelInputHotkeys.ReleaseUnheldHotkeys(controls, keyboard, ref actions.HotkeyLatchedMask);
        var leftDown = !blockMouseClicks && mouse.IsMainDown();
        var rightDown = !blockMouseClicks && mouse.IsSecondaryDown();
        bool leftReleased;
        byte heldLatchMode = 0;

        if (latch.HoldLeftLatchMode != 0 && (!allowWorldInput || !willStepTick))
        {
            leftReleased = false;
            latch.PrevLeftDown = true;
        }
        else
        {
            heldLatchMode = latch.HoldLeftLatchMode;
            latch.HoldLeftLatchMode = 0;
            leftReleased = latch.PrevLeftDown && !leftDown;
            latch.PrevLeftDown = leftDown;
        }

        var rightPressed = rightDown && !latch.PrevRightDown;
        var rightReleased = latch.PrevRightDown && !rightDown;
        var bothDown = leftDown && rightDown;
        latch.PrevRightDown = rightDown;
        latch.LeftReleased = leftReleased;

        if (!allowWorldInput)
        {
            ClearRightDrag();

            if (allowViewportCursor)
            {
                var forward = 0f;
                var strafe = 0f;
                var turn = 0f;
                var isCoasting = false;
                var keyMoveActive = !leftDown && PollKeyboardMovement(keyboard, ref forward, ref strafe, ref turn);

                if (!keyMoveActive
                    && motor.Physics.WalkAccel > 0
                    && pointer.ActiveCursorRegion is 0 or 1 or 2 or 6 or 7 or 8)
                {
                    var ignoredTurn = 0f;
                    var regionPos = IsModernWidescreenActive ? actions.Widescreen.RegionPos : pointer.CursorPos;
                    LevelInputHotkeys.ApplyMouseRegionMovement(
                        pointer.ActiveCursorRegion, regionPos, ref forward, ref strafe, ref ignoredTurn);
                    isCoasting = true;
                }

                actions.LastUiActionWasHudBarClick = false;
                var restHotkey = LevelInputHotkeys.PollHotkeys(controls, keyboard, ref actions.HotkeyLatchedMask);
                return (new(new(forward, strafe, turn, -1, false, false, false, false, isCoasting), false), restHotkey);
            }

            return (default, LevelUiAction.None);
        }

        if (rightPressed)
        {
            pointer.RightPressStart = ViewportCursorPosition;
            latch.RightDraggedAsSwing = false;
        }

        var movement = PollMovementAndInteract(keyboard, leftDown, leftReleased && heldLatchMode < 2, bothDown);
        var swingTriggered = PollRightDragSwing(rightDown);

        if (swingTriggered)
            latch.RightDraggedAsSwing = true;

        var action = PollHotkeysAndMouse(keyboard, leftReleased && heldLatchMode == 0, rightReleased, swingTriggered);
        return (movement, action);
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
        actions.Widescreen.IsWidescreen = useModernMap && mapped.IsWidescreen;

        if (actions.Overrides.ViewCenterCursorHold is { } hold)
        {
            if (hold.HoldThroughFirstTick)
            {
                actions.Overrides.ViewCenterCursorHold = null;

                if (rawPos == hold.RawExitPos)
                {
                    ApplyHeldCursor(hold.SavedPos, hold.SavedRegion, allowWorldInput || allowViewportCursor);
                    return;
                }
            }
            else if (!willStepTick)
            {
                if (rawPos == hold.RawExitPos)
                {
                    ApplyHeldCursor(hold.SavedPos, hold.SavedRegion, allowWorldInput || allowViewportCursor);
                    return;
                }

                actions.Overrides.ViewCenterCursorHold = null;
            }
            else actions.Overrides.ViewCenterCursorHold = null;
        }

        var overrodePos = false;

        if (actions.Overrides.PendingCursorOverride is { } curOverride)
        {
            if (rawPos == curOverride.RawPosAtOverride)
            {
                rawPos = curOverride.OverridePos;
                overrodePos = true;
            }
            else actions.Overrides.PendingCursorOverride = null;
        }

        pointer.CursorPos = rawPos;
        var activeWidescreen = actions.Widescreen.IsWidescreen && !overrodePos;
        var mappedRegionPos = activeWidescreen
            ? LevelInputHotkeys.MapWidescreenRegionPos(mapped.WindowUv, rawPos.Y, mapped.ViewportClassicWidth)
            : rawPos;
        actions.Widescreen.ViewportPos = activeWidescreen ? mapped.ViewportPos : rawPos;
        actions.Widescreen.RegionPos = mappedRegionPos;
        var deltaPos = activeWidescreen ? mapped.ViewportPos : rawPos;

        if (latch.HasPrevCursor)
        {
            if (latch.PrevRightDown && mouse.IsSecondaryDown())
            {
                latch.RawDelta = new(
                    latch.RawDelta.X + (deltaPos.X - pointer.PrevCursorForDelta.X) * 4,
                    latch.RawDelta.Y + (deltaPos.Y - pointer.PrevCursorForDelta.Y) * 4);
            }
        }
        else latch.HasPrevCursor = true;

        pointer.PrevCursorForDelta = deltaPos;
        var showRegion = (allowWorldInput || allowViewportCursor) && pointer.CursorPos.Y < LevelClassicHudRenderer.HudTopY;
        pointer.ActiveCursorRegion = showRegion ? LevelInputHotkeys.FindViewportRegion(mappedRegionPos) : -1;
    }

    private void ApplyHeldCursor(Vec2i savedPos, int savedRegion, bool allowRegion)
    {
        pointer.CursorPos = savedPos;
        pointer.PrevCursorForDelta = savedPos;
        pointer.ActiveCursorRegion = allowRegion ? savedRegion : -1;
        actions.Widescreen.ViewportPos = savedPos;
        actions.Widescreen.RegionPos = savedPos;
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

        if (!keyMoveActive && pointer.ActiveCursorRegion >= 0)
        {
            if (pointer.ActiveCursorRegion == 4)
            {
                if (leftReleased)
                {
                    interact = true;
                    actions.LastInteractWasMouseClick = true;
                }
            }
            else if (leftDown)
            {
                var regionPos = IsModernWidescreenActive ? actions.Widescreen.RegionPos : pointer.CursorPos;
                LevelInputHotkeys.ApplyMouseRegionMovement(
                    pointer.ActiveCursorRegion, regionPos, ref forward, ref strafe, ref turn);
            }
            else if (motor.Physics.WalkAccel > 0 && pointer.ActiveCursorRegion is 0 or 1 or 2 or 6 or 7 or 8)
            {
                var ignoredTurn = 0f;
                var regionPos = IsModernWidescreenActive ? actions.Widescreen.RegionPos : pointer.CursorPos;
                LevelInputHotkeys.ApplyMouseRegionMovement(
                    pointer.ActiveCursorRegion, regionPos, ref forward, ref strafe, ref ignoredTurn);
                isCoasting = true;
            }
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

        if (moveForward != 0f)
        {
            forward += moveForward;
            keyMoveActive = true;
        }

        var turnVal = LevelInputHotkeys.ReadAxisWithPriority(controls.Turn, contextActive, keyboard, false);

        if (turnVal != 0f)
        {
            if (ctrlHeld)
                strafe += turnVal;
            else turn += turnVal;

            keyMoveActive = true;
        }

        return keyMoveActive;
    }

    private bool PollRightDragSwing(bool rightDown)
    {
        if (!motor.IsWeaponDrawn || !rightDown || pointer.CursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            latch.RightDragActive = false;
            pointer.DragAccumX = 0;
            pointer.DragAccumY = 0;
            return false;
        }

        var dragCursor = ViewportCursorPosition;

        if (!latch.RightDragActive)
        {
            latch.RightDragActive = true;
            pointer.LastDragCursor = dragCursor;
            pointer.DragAccumX = 0;
            pointer.DragAccumY = 0;
            return false;
        }

        pointer.DragAccumX += dragCursor.X - pointer.LastDragCursor.X;
        pointer.DragAccumY += dragCursor.Y - pointer.LastDragCursor.Y;
        pointer.LastDragCursor = dragCursor;

        if (motor.Feedback.WeaponSwingFrame != 0)
        {
            pointer.DragAccumX = 0;
            pointer.DragAccumY = 0;
            return false;
        }

        var absX = Math.Abs(pointer.DragAccumX);
        var absY = Math.Abs(pointer.DragAccumY);
        var dist = Math.Max(absX, absY) + (Math.Min(absX, absY) >> 1);

        if (dist < SwingDragThresholdPx)
            return false;

        actions.LastSwingSector = (int)Math.Round(Math.Atan2(pointer.DragAccumX, -pointer.DragAccumY) * (8.0 / Math.PI)) & 0x0F;
        pointer.DragAccumX = 0;
        pointer.DragAccumY = 0;
        return true;
    }

    private LevelUiAction PollHotkeysAndMouse(
        RootKeyboard? keyboard,
        bool leftReleased,
        bool rightReleased,
        bool swingTriggered)
    {
        actions.LastUiActionWasHudBarClick = false;
        var hotkey = LevelInputHotkeys.PollHotkeys(controls, keyboard, ref actions.HotkeyLatchedMask);

        if (hotkey != LevelUiAction.None)
            return hotkey;

        if (swingTriggered)
            return LevelUiAction.AttackSwing;

        if ((leftReleased || rightReleased) && pointer.CursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            var hudCursor = ViewportCursorPosition;
            var hudAction = rightReleased
                ? LevelInputHotkeys.PollHudRightClick(hudCursor)
                : LevelInputHotkeys.PollHudButtonClick(hudCursor);
            actions.LastUiActionWasHudBarClick = hudAction != LevelUiAction.None || !IsModernWidescreenActive;
            return hudAction;
        }

        if (rightReleased && !latch.RightDraggedAsSwing)
        {
            var inspectCursor = ViewportCursorPosition;
            var dx = Math.Abs(inspectCursor.X - pointer.RightPressStart.X);
            var dy = Math.Abs(inspectCursor.Y - pointer.RightPressStart.Y);
            var dragDist = Math.Max(dx, dy) + (Math.Min(dx, dy) >> 1);

            if (!motor.IsWeaponDrawn || dragDist < SwingDragThresholdPx)
            {
                pointer.LastInspectCursor = pointer.CursorPos;
                actions.Widescreen.LastInspectViewportPos = inspectCursor;
                var regionPos = IsModernWidescreenActive ? actions.Widescreen.RegionPos : pointer.CursorPos;
                actions.Widescreen.LastInspectInCenterRegion = LevelInputHotkeys.FindViewportRegion(regionPos) == 4;
                return LevelUiAction.InspectViewport;
            }
        }

        return LevelUiAction.None;
    }
}
