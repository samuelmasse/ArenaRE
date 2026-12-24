namespace ArenaRE;

/// <summary>Pure cursor override, right-drag swing, mouse-button latch, and viewport-region input helpers.</summary>
public static class LevelInputPointerHelper
{
    private const int SwingDragThresholdPx = 10;

    /// <summary>Applies a temporary classic cursor coordinate override or armed post-shop view-center cursor hold.</summary>
    public static void SetPendingCursorOverride(
        ref LevelInputPointerState pointer, ref LevelInputActionState actions, Vec2i overridePos, Vec2i rawPosAtOverride)
    {
        if (actions.Overrides.ArmedShopResume is { } armed)
        {
            actions.Overrides.ArmedShopResume = null;
            var savedPos = armed.SavedPos ?? pointer.CursorPos;
            var savedRegion = savedPos.Y < LevelClassicHudRenderer.HudTopY
                ? LevelInputHotkeys.FindViewportRegion(savedPos)
                : -1;
            var holdFirstTick = overridePos.Y < LevelClassicHudRenderer.HudTopY;
            actions.Overrides.ViewCenterCursorHold = (savedPos, savedRegion, rawPosAtOverride, holdFirstTick);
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

    /// <summary>Advances the held left-button latch state and returns whether a fresh left release occurred.</summary>
    public static (bool LeftReleased, byte HeldLatchMode) StepLeftButtonLatch(
        ref LevelInputLatchState latch, bool leftDown, bool allowWorldInput, bool willStepTick)
    {
        if (latch.HoldLeftLatchMode != 0 && (!allowWorldInput || !willStepTick))
        {
            latch.PrevLeftDown = true;
            return (false, 0);
        }

        var heldLatchMode = latch.HoldLeftLatchMode;
        latch.HoldLeftLatchMode = 0;
        var leftReleased = latch.PrevLeftDown && !leftDown;
        latch.PrevLeftDown = leftDown;
        return (leftReleased, heldLatchMode);
    }

    /// <summary>Updates classic/widescreen cursor state, raw right-drag delta, and active 9-zone region.</summary>
    public static void UpdateCursorAndDelta(
        ref LevelInputPointerState pointer,
        ref LevelInputLatchState latch,
        ref LevelInputActionState actions,
        Vec2i rawPos,
        ModernClassicPointer mapped,
        bool useModernMap,
        bool secondaryHeldForDelta,
        bool allowRegion,
        bool willStepTick)
    {
        actions.Widescreen.IsWidescreen = useModernMap && mapped.IsWidescreen;

        if (TryApplyViewCenterHold(ref pointer, ref actions, rawPos, allowRegion, willStepTick))
            return;

        var overrodePos = ApplyCursorOverride(ref actions, ref rawPos);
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
            if (secondaryHeldForDelta)
            {
                latch.RawDelta = new(
                    latch.RawDelta.X + (deltaPos.X - pointer.PrevCursorForDelta.X) * 4,
                    latch.RawDelta.Y + (deltaPos.Y - pointer.PrevCursorForDelta.Y) * 4);
            }
        }
        else latch.HasPrevCursor = true;

        pointer.PrevCursorForDelta = deltaPos;
        var showRegion = allowRegion && pointer.CursorPos.Y < LevelClassicHudRenderer.HudTopY;
        pointer.ActiveCursorRegion = showRegion ? LevelInputHotkeys.FindViewportRegion(mappedRegionPos) : -1;
    }

    /// <summary>Applies viewport-region mouse movement, center-zone click interact, or walk-accel coasting.</summary>
    public static void ApplyViewportMouseMovement(
        in LevelInputPointerState pointer,
        ref LevelInputActionState actions,
        bool isModernWidescreen,
        int walkAccel,
        bool leftDown,
        bool leftReleased,
        ref float forward,
        ref float strafe,
        ref float turn,
        out bool interact,
        out bool isCoasting)
    {
        interact = false;
        isCoasting = false;

        if (pointer.ActiveCursorRegion < 0)
            return;

        if (pointer.ActiveCursorRegion == 4)
        {
            if (leftReleased)
            {
                interact = true;
                actions.LastInteractWasMouseClick = true;
            }

            return;
        }

        if (leftDown)
        {
            var regionPos = isModernWidescreen ? actions.Widescreen.RegionPos : pointer.CursorPos;
            LevelInputHotkeys.ApplyMouseRegionMovement(pointer.ActiveCursorRegion, regionPos, ref forward, ref strafe, ref turn);
            return;
        }

        isCoasting = TryApplyCoastingMovement(in pointer, in actions, isModernWidescreen, walkAccel, ref forward, ref strafe);
    }

    /// <summary>Applies walk-acceleration coasting when the pointer rests in an upper or lower viewport movement zone.</summary>
    public static bool TryApplyCoastingMovement(
        in LevelInputPointerState pointer,
        in LevelInputActionState actions,
        bool isModernWidescreen,
        int walkAccel,
        ref float forward,
        ref float strafe)
    {
        if (walkAccel <= 0 || pointer.ActiveCursorRegion is not (0 or 1 or 2 or 6 or 7 or 8))
            return false;

        var ignoredTurn = 0f;
        var regionPos = isModernWidescreen ? actions.Widescreen.RegionPos : pointer.CursorPos;
        LevelInputHotkeys.ApplyMouseRegionMovement(pointer.ActiveCursorRegion, regionPos, ref forward, ref strafe, ref ignoredTurn);
        return true;
    }

    /// <summary>Tracks right-drag weapon swing accumulation and triggers a 16-sector melee swing past threshold.</summary>
    public static bool PollRightDragSwing(
        ref LevelInputPointerState pointer,
        ref LevelInputLatchState latch,
        ref LevelInputActionState actions,
        Vec2i dragCursor,
        bool isWeaponDrawn,
        bool rightDown,
        int weaponSwingFrame)
    {
        if (!isWeaponDrawn || !rightDown || pointer.CursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            latch.RightDragActive = false;
            pointer.DragAccumX = 0;
            pointer.DragAccumY = 0;
            return false;
        }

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

        if (weaponSwingFrame != 0)
        {
            pointer.DragAccumX = 0;
            pointer.DragAccumY = 0;
            return false;
        }

        var absX = Math.Abs(pointer.DragAccumX);
        var absY = Math.Abs(pointer.DragAccumY);

        if (Math.Max(absX, absY) + (Math.Min(absX, absY) >> 1) < SwingDragThresholdPx)
            return false;

        actions.LastSwingSector = (int)Math.Round(Math.Atan2(pointer.DragAccumX, -pointer.DragAccumY) * (8.0 / Math.PI)) & 0x0F;
        pointer.DragAccumX = 0;
        pointer.DragAccumY = 0;
        return true;
    }

    /// <summary>Resolves HUD bar clicks or right-release viewport inspect actions after hotkeys and swing checks.</summary>
    public static LevelUiAction PollMouseUiAction(
        ref LevelInputPointerState pointer,
        in LevelInputLatchState latch,
        ref LevelInputActionState actions,
        Vec2i viewportCursorPos,
        bool isModernWidescreen,
        bool isWeaponDrawn,
        bool leftReleased,
        bool rightReleased)
    {
        if ((leftReleased || rightReleased) && pointer.CursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            var hudAction = rightReleased
                ? LevelInputHotkeys.PollHudRightClick(viewportCursorPos)
                : LevelInputHotkeys.PollHudButtonClick(viewportCursorPos);
            actions.LastUiActionWasHudBarClick = hudAction != LevelUiAction.None || !isModernWidescreen;
            actions.LastUiActionWasRightRelease = rightReleased;
            return hudAction;
        }

        if (rightReleased && !latch.RightDraggedAsSwing)
        {
            var dx = Math.Abs(viewportCursorPos.X - pointer.RightPressStart.X);
            var dy = Math.Abs(viewportCursorPos.Y - pointer.RightPressStart.Y);
            var dragDist = Math.Max(dx, dy) + (Math.Min(dx, dy) >> 1);

            if (!isWeaponDrawn || dragDist < SwingDragThresholdPx)
            {
                pointer.LastInspectCursor = pointer.CursorPos;
                actions.Widescreen.LastInspectViewportPos = viewportCursorPos;
                var regionPos = isModernWidescreen ? actions.Widescreen.RegionPos : pointer.CursorPos;
                actions.Widescreen.LastInspectInCenterRegion = LevelInputHotkeys.FindViewportRegion(regionPos) == 4;
                return LevelUiAction.InspectViewport;
            }
        }

        return LevelUiAction.None;
    }

    private static bool TryApplyViewCenterHold(
        ref LevelInputPointerState pointer, ref LevelInputActionState actions, Vec2i rawPos, bool allowRegion, bool willStepTick)
    {
        if (actions.Overrides.ViewCenterCursorHold is not { } hold)
            return false;

        if (hold.HoldThroughFirstTick)
        {
            actions.Overrides.ViewCenterCursorHold = null;

            if (rawPos == hold.RawExitPos)
            {
                ApplyHeldCursor(ref pointer, ref actions, hold.SavedPos, hold.SavedRegion, allowRegion);
                return true;
            }

            return false;
        }

        if (!willStepTick)
        {
            if (rawPos == hold.RawExitPos)
            {
                ApplyHeldCursor(ref pointer, ref actions, hold.SavedPos, hold.SavedRegion, allowRegion);
                return true;
            }

            actions.Overrides.ViewCenterCursorHold = null;
            return false;
        }

        actions.Overrides.ViewCenterCursorHold = null;
        return false;
    }

    private static void ApplyHeldCursor(
        ref LevelInputPointerState pointer, ref LevelInputActionState actions, Vec2i savedPos, int savedRegion, bool allowRegion)
    {
        pointer.CursorPos = savedPos;
        pointer.PrevCursorForDelta = savedPos;
        pointer.ActiveCursorRegion = allowRegion ? savedRegion : -1;
        actions.Widescreen.ViewportPos = savedPos;
        actions.Widescreen.RegionPos = savedPos;
    }

    private static bool ApplyCursorOverride(ref LevelInputActionState actions, ref Vec2i rawPos)
    {
        if (actions.Overrides.PendingCursorOverride is not { } curOverride)
            return false;

        if (rawPos == curOverride.RawPosAtOverride)
        {
            rawPos = curOverride.OverridePos;
            return true;
        }

        actions.Overrides.PendingCursorOverride = null;
        return false;
    }
}
