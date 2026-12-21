namespace ArenaRE;

/// <summary>Classic 9-zone viewport mouse movement, right-drag weapon swing, right-click inspect, and keyboard controller.</summary>
[Level]
public class LevelInputController(
    RootCanvas canvas,
    RootMouse mouse,
    AppControls controls,
    LevelPlayerMotor motor)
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
    private (Vec2i OverridePos, Vec2i RawPosAtOverride)? pendingCursorOverride;

    /// <summary>Gets the latest 320x200 classic cursor coordinate.</summary>
    public Vec2i CursorPosition => pointer.CursorPos;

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

    /// <summary>Gets the HUD button most recently right-clicked for <see cref="LevelUiAction.HudRightClickInfo"/>.</summary>
    public HudButtonId LastRightClickedHudButton => actions.LastRightClickedHudButton;

    /// <summary>Gets the 320x200 viewport cursor coordinate of the most recent <see cref="LevelUiAction.InspectViewport"/> click.</summary>
    public Vec2i LastInspectCursor => pointer.LastInspectCursor;

    /// <summary>Gets whether Left or Right Shift was held during the latest poll.</summary>
    public bool IsShiftHeld => actions.ShiftHeld;

    /// <summary>Gets whether the latest interact press originated from a 3D viewport click.</summary>
    public bool LastInteractWasMouseClick => actions.LastInteractWasMouseClick;

    /// <summary>Injects synthetic raw mouse mickeys for deterministic right-drag swings.</summary>
    public void InjectMouseDelta(int dx, int dy)
    {
        latch.RawDeltaX += dx;
        latch.RawDeltaY += dy;
    }

    /// <summary>Consumes and returns accumulated classic mouse delta since the last weapon-frame step.</summary>
    public (int Dx, int Dy) ConsumeRawMouseDelta()
    {
        var dx = latch.RawDeltaX;
        var dy = latch.RawDeltaY;
        latch.RawDeltaX = 0;
        latch.RawDeltaY = 0;
        return (dx, dy);
    }

    /// <summary>Restores the active viewport cursor region after a blocking in-frame modal closes.</summary>
    public void RestoreCursorRegion(int region) => pointer.ActiveCursorRegion = region;

    /// <summary>Overrides the classic viewport inspect coordinate (used by Modern center-crosshair inspect).</summary>
    public void SetInspectCursor(Vec2i pos) => pointer.LastInspectCursor = pos;

    /// <summary>Temporarily overrides classic cursor coordinates until the raw pointer moves away from <paramref name="rawPosAtOverride"/>.</summary>
    public void SetPendingCursorOverride(Vec2i overridePos, Vec2i rawPosAtOverride)
    {
        pendingCursorOverride = (overridePos, rawPosAtOverride);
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
        actions.LastRightClickedHudButton = HudButtonId.None;
    }

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(bool allowWorldInput) =>
        Poll(allowWorldInput, false, false);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(bool allowWorldInput, bool allowViewportCursor) =>
        Poll(allowWorldInput, allowViewportCursor, false);

    /// <summary>Polls classic viewport movement, weapon swings, HUD bar clicks, and hotkeys with optional UI mouse suppression.</summary>
    public (LevelControlInput Movement, LevelUiAction Action) Poll(
        bool allowWorldInput,
        bool allowViewportCursor,
        bool blockMouseClicks)
    {
        UpdateCursorAndDelta(allowWorldInput, allowViewportCursor);
        var leftDown = !blockMouseClicks && mouse.IsMainDown();
        var rightDown = !blockMouseClicks && mouse.IsSecondaryDown();
        var leftReleased = latch.PrevLeftDown && !leftDown;
        var rightPressed = rightDown && !latch.PrevRightDown;
        var rightReleased = latch.PrevRightDown && !rightDown;
        var bothDown = leftDown && rightDown;
        latch.PrevLeftDown = leftDown;
        latch.PrevRightDown = rightDown;
        latch.LeftReleased = leftReleased;

        if (!allowWorldInput)
        {
            ClearRightDrag();
            return (default, LevelUiAction.None);
        }

        if (rightPressed)
        {
            pointer.RightPressStart = pointer.CursorPos;
            latch.RightDraggedAsSwing = false;
        }

        var movement = PollMovementAndInteract(leftDown, leftReleased, bothDown);
        var swingTriggered = PollRightDragSwing(rightDown);

        if (swingTriggered)
            latch.RightDraggedAsSwing = true;

        var action = PollHotkeysAndMouse(leftReleased, rightReleased, swingTriggered);
        return (movement, action);
    }

    private void UpdateCursorAndDelta(bool allowWorldInput, bool allowViewportCursor)
    {
        var rawPos = AppVulkanPresenter.MapWindowToClassic(mouse.Position, canvas.Size);

        if (pendingCursorOverride is { } curOverride)
        {
            if (rawPos == curOverride.RawPosAtOverride)
                rawPos = curOverride.OverridePos;
            else pendingCursorOverride = null;
        }

        pointer.CursorPos = rawPos;

        if (latch.HasPrevCursor)
        {
            if (latch.PrevRightDown && mouse.IsSecondaryDown())
            {
                latch.RawDeltaX += (pointer.CursorPos.X - pointer.PrevCursorForDelta.X) * 4;
                latch.RawDeltaY += (pointer.CursorPos.Y - pointer.PrevCursorForDelta.Y) * 4;
            }
        }
        else latch.HasPrevCursor = true;

        pointer.PrevCursorForDelta = pointer.CursorPos;
        var showRegion = (allowWorldInput || allowViewportCursor) && pointer.CursorPos.Y < LevelClassicHudRenderer.HudTopY;
        pointer.ActiveCursorRegion = showRegion ? LevelInputHotkeys.FindViewportRegion(pointer.CursorPos) : -1;
    }

    private void ClearRightDrag()
    {
        latch.RightDragActive = false;
        latch.RightDraggedAsSwing = false;
        pointer.DragAccumX = 0;
        pointer.DragAccumY = 0;
    }

    private LevelControlInput PollMovementAndInteract(bool leftDown, bool leftReleased, bool bothDown)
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

        if (controls.Interact.WasPressed)
            interact = true;

        var keyMoveActive = !leftDown && PollKeyboardMovement(ref forward, ref strafe, ref turn);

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
                LevelInputHotkeys.ApplyMouseRegionMovement(
                    pointer.ActiveCursorRegion, pointer.CursorPos, ref forward, ref strafe, ref turn);
            }
            else if (motor.Physics.WalkAccel > 0 && pointer.ActiveCursorRegion is 0 or 1 or 2 or 6 or 7 or 8)
            {
                var ignoredTurn = 0f;
                LevelInputHotkeys.ApplyMouseRegionMovement(
                    pointer.ActiveCursorRegion, pointer.CursorPos, ref forward, ref strafe, ref ignoredTurn);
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

    private bool PollKeyboardMovement(ref float forward, ref float strafe, ref float turn)
    {
        var ctrlHeld = controls.StrafeOn.IsDown;
        var keyMoveActive = false;
        var moveForward = controls.MoveForward.Value;

        if (moveForward != 0f)
        {
            forward += moveForward;
            keyMoveActive = true;
        }

        var turnVal = controls.Turn.Value;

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

        if (!latch.RightDragActive)
        {
            latch.RightDragActive = true;
            pointer.LastDragCursor = pointer.CursorPos;
            pointer.DragAccumX = 0;
            pointer.DragAccumY = 0;
            return false;
        }

        pointer.DragAccumX += pointer.CursorPos.X - pointer.LastDragCursor.X;
        pointer.DragAccumY += pointer.CursorPos.Y - pointer.LastDragCursor.Y;
        pointer.LastDragCursor = pointer.CursorPos;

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

    private LevelUiAction PollHotkeysAndMouse(bool leftReleased, bool rightReleased, bool swingTriggered)
    {
        var hotkey = LevelInputHotkeys.PollHotkeys(controls);

        if (hotkey != LevelUiAction.None)
            return hotkey;

        if (swingTriggered)
            return LevelUiAction.AttackSwing;

        if ((leftReleased || rightReleased) && pointer.CursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            return rightReleased
                ? LevelInputHotkeys.PollHudRightClick(pointer.CursorPos)
                : LevelInputHotkeys.PollHudButtonClick(pointer.CursorPos);
        }

        if (rightReleased && !latch.RightDraggedAsSwing && !motor.IsWeaponDrawn)
        {
            var dx = Math.Abs(pointer.CursorPos.X - pointer.RightPressStart.X);
            var dy = Math.Abs(pointer.CursorPos.Y - pointer.RightPressStart.Y);
            var dragDist = Math.Max(dx, dy) + (Math.Min(dx, dy) >> 1);

            if (dragDist < SwingDragThresholdPx)
            {
                pointer.LastInspectCursor = pointer.CursorPos;
                return LevelUiAction.InspectViewport;
            }
        }

        return LevelUiAction.None;
    }
}
