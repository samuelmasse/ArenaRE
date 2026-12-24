namespace ArenaRE;

/// <summary>Pure classic 9-zone viewport movement, hotkey dispatch, and HUD bar hit-testing rules.</summary>
public static class LevelInputHotkeys
{
    private static readonly Box2i[] ViewportRegions =
    [
        new(new(0, 0), new(135, 40)),
        new(new(136, 0), new(185, 40)),
        new(new(186, 0), new(319, 40)),
        new(new(0, 41), new(86, 115)),
        new(new(87, 41), new(234, 115)),
        new(new(235, 41), new(319, 115)),
        new(new(0, 116), new(135, 146)),
        new(new(136, 116), new(185, 146)),
        new(new(186, 116), new(319, 146)),
    ];

    /// <summary>Resolves the 0..8 viewport cursor region containing <paramref name="pos"/>.</summary>
    public static int FindViewportRegion(Vec2i pos)
    {
        for (var i = 0; i < ViewportRegions.Length; i++)
        {
            if (Contains(ViewportRegions[i], pos))
                return i;
        }

        return 4;
    }

    /// <summary>
    /// Maps a widescreen pointer into classic 9-zone coordinates by anchoring the outer turn and strafe
    /// bands to the physical left/right screen edges at their classic pixel widths and expanding the center bands.
    /// </summary>
    public static Vec2i MapWidescreenRegionPos(Vec2 windowUv, int classicY, float viewportClassicWidth)
    {
        var totalW = MathF.Max(ClassicFramebuffer.Width, viewportClassicWidth);
        var fromLeft = (int)MathF.Floor(Math.Clamp(windowUv.X, 0f, 1f) * totalW);
        var fromRight = (int)MathF.Floor(Math.Clamp(1f - windowUv.X, 0f, 1f) * totalW);
        var isMiddleRow = classicY >= ViewportRegions[3].Min.Y && classicY <= ViewportRegions[3].Max.Y;
        var leftMax = isMiddleRow ? ViewportRegions[3].Max.X : ViewportRegions[0].Max.X;
        var rightMin = isMiddleRow ? ViewportRegions[5].Min.X : ViewportRegions[2].Min.X;
        var rightSpan = (ClassicFramebuffer.Width - 1) - rightMin;

        if (fromLeft <= leftMax)
            return new(Math.Clamp(fromLeft, 0, leftMax), classicY);

        if (fromRight <= rightSpan)
            return new(Math.Clamp((ClassicFramebuffer.Width - 1) - fromRight, rightMin, ClassicFramebuffer.Width - 1), classicY);

        return new(ClassicFramebuffer.Width / 2, classicY);
    }

    /// <summary>Applies continuous 9-zone mouse movement inside <paramref name="region"/> with integer 8-bit scaling.</summary>
    public static void ApplyMouseRegionMovement(int region, Vec2i pos, ref float forward, ref float strafe, ref float turn)
    {
        var r = ViewportRegions[region];
        var spanX = Math.Max(1, r.Max.X - r.Min.X);
        var spanY = Math.Max(1, r.Max.Y - r.Min.Y);

        switch (region)
        {
            case 0:
                forward += ComputeRegionFraction(r.Max.Y - pos.Y, spanY) / 256f;
                turn -= ComputeRegionFraction(r.Max.X - pos.X, spanX) / 256f;
                break;

            case 1:
                forward += ComputeRegionFraction(r.Max.Y - pos.Y, spanY) / 256f;
                break;

            case 2:
                forward += ComputeRegionFraction(r.Max.Y - pos.Y, spanY) / 256f;
                turn += ComputeRegionFraction(pos.X - r.Min.X, spanX) / 256f;
                break;

            case 3:
                turn -= ComputeRegionFraction(r.Max.X - pos.X, spanX) / 256f;
                break;

            case 5:
                turn += ComputeRegionFraction(pos.X - r.Min.X, spanX) / 256f;
                break;

            case 6:
                strafe -= ComputeRegionFraction(r.Max.X - pos.X, spanX) / 256f;
                break;

            case 7:
                forward -= ComputeRegionFraction(pos.Y - r.Min.Y, spanY) / 256f;
                break;

            case 8:
                strafe += ComputeRegionFraction(pos.X - r.Min.X, spanX) / 256f;
                break;
        }
    }

    private static int ComputeRegionFraction(int distance, int span) =>
        (int)((uint)(ushort)(Math.Max(0, distance) << 8) / (uint)span);

    /// <summary>Polls classic Arena single-press level hotkeys in canonical priority order.</summary>
    public static LevelUiAction PollHotkeys(AppControls controls, ref uint latchedMask) =>
        PollHotkeys(controls, null, ref latchedMask);

    /// <summary>Polls classic Arena single-press level hotkeys using optional physical keyboard state for held-across-modal keys.</summary>
    public static LevelUiAction PollHotkeys(AppControls controls, RootKeyboard? keyboard, ref uint latchedMask) =>
        PollHotkeys(controls, keyboard, ref latchedMask, true);

    /// <summary>
    /// Polls classic Arena single-press level hotkeys, clearing released hotkey latches only when
    /// <paramref name="allowClearLatch"/> is true.
    /// </summary>
    public static LevelUiAction PollHotkeys(
        AppControls controls, RootKeyboard? keyboard, ref uint latchedMask, bool allowClearLatch)
    {
        var speedStep = controls.FrameDelay.DigitalStep;

        if (speedStep < 0)
            return LevelUiAction.FrameDelaySlower;

        if (speedStep > 0)
            return LevelUiAction.FrameDelayFaster;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.ShowCoords, keyboard, 0, ref latchedMask, allowClearLatch))
            return LevelUiAction.ShowCoords;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.CycleHurtMode, keyboard, 1, ref latchedMask, allowClearLatch))
            return LevelUiAction.CycleHurtMode;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.ToggleF4Mode, keyboard, 2, ref latchedMask, allowClearLatch))
            return LevelUiAction.ToggleF4Mode;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.OptionsMenu, keyboard, 3, ref latchedMask, allowClearLatch))
            return LevelUiAction.OptionsMenu;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.ToggleWeapon, keyboard, 4, ref latchedMask, allowClearLatch))
            return LevelUiAction.ToggleWeapon;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.RecastLastSpell, keyboard, 5, ref latchedMask, allowClearLatch))
            return LevelUiAction.RecastLastSpell;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.CastSpell, keyboard, 6, ref latchedMask, allowClearLatch))
            return LevelUiAction.CastSpell;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.Pilfer, keyboard, 7, ref latchedMask, allowClearLatch))
            return LevelUiAction.Pilfer;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.StatusBox, keyboard, 8, ref latchedMask, allowClearLatch))
            return LevelUiAction.StatusBox;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.UseItem, keyboard, 9, ref latchedMask, allowClearLatch))
            return LevelUiAction.UseItem;

        return PollSecondaryHotkeys(controls, keyboard, ref latchedMask, allowClearLatch);
    }

    /// <summary>Latches hotkey bits for any action whose physical key is currently held down.</summary>
    public static void LatchHeldHotkeys(AppControls controls, RootKeyboard? keyboard, ref uint latchedMask)
    {
        LevelInputKeyPollHelper.LatchIfDown(controls.ShowCoords, keyboard, 0, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.CycleHurtMode, keyboard, 1, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.ToggleF4Mode, keyboard, 2, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.OptionsMenu, keyboard, 3, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.ToggleWeapon, keyboard, 4, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.RecastLastSpell, keyboard, 5, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.CastSpell, keyboard, 6, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.Pilfer, keyboard, 7, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.StatusBox, keyboard, 8, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.UseItem, keyboard, 9, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.WorldMap, keyboard, 10, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.Automap, keyboard, 11, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.CharacterSheet, keyboard, 12, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.ToggleCompass, keyboard, 13, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.Logbook, keyboard, 14, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.CampRest, keyboard, 15, ref latchedMask);
        LevelInputKeyPollHelper.LatchIfDown(controls.ToggleMusicBackend, keyboard, 16, ref latchedMask);
    }

    /// <summary>Clears hotkey latch bits for any action whose physical key is no longer held.</summary>
    public static void ReleaseUnheldHotkeys(AppControls controls, ref uint latchedMask) =>
        ReleaseUnheldHotkeys(controls, null, ref latchedMask);

    /// <summary>Clears hotkey latch bits for any action whose physical key is no longer held.</summary>
    public static void ReleaseUnheldHotkeys(AppControls controls, RootKeyboard? keyboard, ref uint latchedMask)
    {
        if (latchedMask == 0u)
            return;

        LevelInputKeyPollHelper.ClearIfReleased(controls.ShowCoords, keyboard, 0, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.CycleHurtMode, keyboard, 1, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.ToggleF4Mode, keyboard, 2, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.OptionsMenu, keyboard, 3, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.ToggleWeapon, keyboard, 4, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.RecastLastSpell, keyboard, 5, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.CastSpell, keyboard, 6, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.Pilfer, keyboard, 7, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.StatusBox, keyboard, 8, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.UseItem, keyboard, 9, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.WorldMap, keyboard, 10, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.Automap, keyboard, 11, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.CharacterSheet, keyboard, 12, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.ToggleCompass, keyboard, 13, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.Logbook, keyboard, 14, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.CampRest, keyboard, 15, ref latchedMask);
        LevelInputKeyPollHelper.ClearIfReleased(controls.ToggleMusicBackend, keyboard, 16, ref latchedMask);
    }

    /// <summary>Dispatches a left-release click over the bottom HUD button bar.</summary>
    public static LevelUiAction PollHudButtonClick(Vec2i cursorPos)
    {
        if (Contains(LevelClassicHudRenderer.PortraitButtonRect, cursorPos))
            return LevelUiAction.CharacterSheet;

        if (Contains(LevelClassicHudRenderer.WeaponButtonRect, cursorPos))
            return LevelUiAction.ToggleWeapon;

        if (Contains(LevelClassicHudRenderer.MapButtonRect, cursorPos))
            return LevelUiAction.Automap;

        if (Contains(LevelClassicHudRenderer.ThiefButtonRect, cursorPos))
            return LevelUiAction.Pilfer;

        if (Contains(LevelClassicHudRenderer.StatusButtonRect, cursorPos))
            return LevelUiAction.StatusBox;

        if (Contains(LevelClassicHudRenderer.SpellButtonRect, cursorPos))
            return LevelUiAction.CastSpell;

        if (Contains(LevelClassicHudRenderer.LogbookButtonRect, cursorPos))
            return LevelUiAction.Logbook;

        if (Contains(LevelClassicHudRenderer.UseItemButtonRect, cursorPos))
            return LevelUiAction.UseItem;

        if (Contains(LevelClassicHudRenderer.CampButtonRect, cursorPos))
            return LevelUiAction.CampRest;

        return LevelUiAction.None;
    }

    /// <summary>Dispatches a right-release click over the bottom HUD button bar.</summary>
    public static LevelUiAction PollHudRightClick(Vec2i cursorPos)
    {
        if (Contains(LevelClassicHudRenderer.SpellButtonRect, cursorPos))
            return LevelUiAction.RecastLastSpell;

        if (Contains(LevelClassicHudRenderer.MapButtonRect, cursorPos))
            return LevelUiAction.WorldMap;

        return PollHudButtonClick(cursorPos);
    }

    /// <summary>Returns whether <paramref name="point"/> lies within inclusive bounds <paramref name="bounds"/>.</summary>
    public static bool Contains(Box2i bounds, Vec2i point) =>
        point.X >= bounds.Min.X && point.Y >= bounds.Min.Y && point.X <= bounds.Max.X && point.Y <= bounds.Max.Y;

    /// <summary>Reads a 1D movement axis with classic opposing-key priority instead of canceling held opposites.</summary>
    public static float ReadAxisWithPriority(AxisAction action, bool contextActive, RootKeyboard? keyboard, bool positiveWins) =>
        LevelInputKeyPollHelper.ReadAxisWithPriority(action, contextActive, keyboard, positiveWins);

    private static LevelUiAction PollSecondaryHotkeys(
        AppControls controls, RootKeyboard? keyboard, ref uint latchedMask, bool allowClearLatch)
    {
        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.WorldMap, keyboard, 10, ref latchedMask, allowClearLatch))
            return LevelUiAction.WorldMap;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.Automap, keyboard, 11, ref latchedMask, allowClearLatch))
            return LevelUiAction.Automap;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.CharacterSheet, keyboard, 12, ref latchedMask, allowClearLatch))
            return LevelUiAction.CharacterSheet;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.ToggleCompass, keyboard, 13, ref latchedMask, allowClearLatch))
            return LevelUiAction.ToggleCompass;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.Logbook, keyboard, 14, ref latchedMask, allowClearLatch))
            return LevelUiAction.Logbook;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.CampRest, keyboard, 15, ref latchedMask, allowClearLatch))
            return LevelUiAction.CampRest;

        if (LevelInputKeyPollHelper.TryConsumeHotkeyEdge(controls.ToggleMusicBackend, keyboard, 16, ref latchedMask, allowClearLatch))
            return LevelUiAction.ToggleMusicBackend;

        return LevelUiAction.None;
    }
}
