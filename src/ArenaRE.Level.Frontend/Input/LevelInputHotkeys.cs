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
    public static LevelUiAction PollHotkeys(AppControls controls, RootKeyboard? keyboard, ref uint latchedMask)
    {
        var speedStep = controls.FrameDelay.DigitalStep;

        if (speedStep < 0)
            return LevelUiAction.FrameDelaySlower;

        if (speedStep > 0)
            return LevelUiAction.FrameDelayFaster;

        if (TryConsumeHotkeyEdge(controls.ShowCoords, keyboard, 0, ref latchedMask))
            return LevelUiAction.ShowCoords;

        if (TryConsumeHotkeyEdge(controls.CycleHurtMode, keyboard, 1, ref latchedMask))
            return LevelUiAction.CycleHurtMode;

        if (TryConsumeHotkeyEdge(controls.ToggleF4Mode, keyboard, 2, ref latchedMask))
            return LevelUiAction.ToggleF4Mode;

        if (TryConsumeHotkeyEdge(controls.OptionsMenu, keyboard, 3, ref latchedMask))
            return LevelUiAction.OptionsMenu;

        if (TryConsumeHotkeyEdge(controls.ToggleWeapon, keyboard, 4, ref latchedMask))
            return LevelUiAction.ToggleWeapon;

        if (TryConsumeHotkeyEdge(controls.RecastLastSpell, keyboard, 5, ref latchedMask))
            return LevelUiAction.RecastLastSpell;

        if (TryConsumeHotkeyEdge(controls.CastSpell, keyboard, 6, ref latchedMask))
            return LevelUiAction.CastSpell;

        if (TryConsumeHotkeyEdge(controls.Pilfer, keyboard, 7, ref latchedMask))
            return LevelUiAction.Pilfer;

        if (TryConsumeHotkeyEdge(controls.StatusBox, keyboard, 8, ref latchedMask))
            return LevelUiAction.StatusBox;

        if (TryConsumeHotkeyEdge(controls.UseItem, keyboard, 9, ref latchedMask))
            return LevelUiAction.UseItem;

        return PollSecondaryHotkeys(controls, keyboard, ref latchedMask);
    }

    /// <summary>Clears hotkey latch bits for any action whose physical key is no longer held.</summary>
    public static void ReleaseUnheldHotkeys(AppControls controls, ref uint latchedMask) =>
        ReleaseUnheldHotkeys(controls, null, ref latchedMask);

    /// <summary>Clears hotkey latch bits for any action whose physical key is no longer held.</summary>
    public static void ReleaseUnheldHotkeys(AppControls controls, RootKeyboard? keyboard, ref uint latchedMask)
    {
        if (latchedMask == 0u)
            return;

        ClearIfReleased(controls.ShowCoords, keyboard, 0, ref latchedMask);
        ClearIfReleased(controls.CycleHurtMode, keyboard, 1, ref latchedMask);
        ClearIfReleased(controls.ToggleF4Mode, keyboard, 2, ref latchedMask);
        ClearIfReleased(controls.OptionsMenu, keyboard, 3, ref latchedMask);
        ClearIfReleased(controls.ToggleWeapon, keyboard, 4, ref latchedMask);
        ClearIfReleased(controls.RecastLastSpell, keyboard, 5, ref latchedMask);
        ClearIfReleased(controls.CastSpell, keyboard, 6, ref latchedMask);
        ClearIfReleased(controls.Pilfer, keyboard, 7, ref latchedMask);
        ClearIfReleased(controls.StatusBox, keyboard, 8, ref latchedMask);
        ClearIfReleased(controls.UseItem, keyboard, 9, ref latchedMask);
        ClearIfReleased(controls.WorldMap, keyboard, 10, ref latchedMask);
        ClearIfReleased(controls.Automap, keyboard, 11, ref latchedMask);
        ClearIfReleased(controls.CharacterSheet, keyboard, 12, ref latchedMask);
        ClearIfReleased(controls.ToggleCompass, keyboard, 13, ref latchedMask);
        ClearIfReleased(controls.Logbook, keyboard, 14, ref latchedMask);
        ClearIfReleased(controls.CampRest, keyboard, 15, ref latchedMask);
        ClearIfReleased(controls.ToggleMusicBackend, keyboard, 16, ref latchedMask);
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
    public static float ReadAxisWithPriority(
        AxisAction action,
        bool contextActive,
        RootKeyboard? keyboard,
        bool positiveWins)
    {
        if (keyboard != null && contextActive)
        {
            var neg = false;
            var pos = false;
            var bindings = action.Definition.Bindings;

            for (var i = 0; i < bindings.Length; i++)
            {
                var steps = bindings[i].Steps;

                if (bindings[i].Kind != InputBindingKind.AxisComposite || steps.Length != 2)
                    continue;

                if (steps[0].Source == InputSourceKind.Key && keyboard.IsKeyDown((Keys)steps[0].Code))
                    neg = true;

                if (steps[1].Source == InputSourceKind.Key && keyboard.IsKeyDown((Keys)steps[1].Code))
                    pos = true;
            }

            if (neg && pos)
                return positiveWins ? 1f : -1f;
        }

        return action.Value;
    }

    private static LevelUiAction PollSecondaryHotkeys(AppControls controls, RootKeyboard? keyboard, ref uint latchedMask)
    {
        if (TryConsumeHotkeyEdge(controls.WorldMap, keyboard, 10, ref latchedMask))
            return LevelUiAction.WorldMap;

        if (TryConsumeHotkeyEdge(controls.Automap, keyboard, 11, ref latchedMask))
            return LevelUiAction.Automap;

        if (TryConsumeHotkeyEdge(controls.CharacterSheet, keyboard, 12, ref latchedMask))
            return LevelUiAction.CharacterSheet;

        if (TryConsumeHotkeyEdge(controls.ToggleCompass, keyboard, 13, ref latchedMask))
            return LevelUiAction.ToggleCompass;

        if (TryConsumeHotkeyEdge(controls.Logbook, keyboard, 14, ref latchedMask))
            return LevelUiAction.Logbook;

        if (TryConsumeHotkeyEdge(controls.CampRest, keyboard, 15, ref latchedMask))
            return LevelUiAction.CampRest;

        if (TryConsumeHotkeyEdge(controls.ToggleMusicBackend, keyboard, 16, ref latchedMask))
            return LevelUiAction.ToggleMusicBackend;

        return LevelUiAction.None;
    }

    private static bool TryConsumeHotkeyEdge(DigitalAction action, RootKeyboard? keyboard, int bit, ref uint latchedMask)
    {
        var mask = 1u << bit;

        if (!IsActionDown(action, keyboard))
        {
            latchedMask &= ~mask;
            return action.WasPressed;
        }

        if ((latchedMask & mask) != 0u)
            return false;

        latchedMask |= mask;
        return true;
    }

    private static void ClearIfReleased(DigitalAction action, RootKeyboard? keyboard, int bit, ref uint latchedMask)
    {
        if (!IsActionDown(action, keyboard))
            latchedMask &= ~(1u << bit);
    }

    private static bool IsActionDown(DigitalAction action, RootKeyboard? keyboard)
    {
        if (action.IsDown)
            return true;

        if (keyboard == null)
            return false;

        var bindings = action.Definition.Bindings;
        var exactModifiers = action.Definition.Options.ModifierMatch == InputModifierMatch.Exact;
        var activeModifiers = ReadModifiers(keyboard);

        for (var i = 0; i < bindings.Length; i++)
        {
            var steps = bindings[i].Steps;

            if (steps.Length != 1 || steps[0].Source != InputSourceKind.Key)
                continue;

            var step = steps[0];

            if (!keyboard.IsKeyDown((Keys)step.Code))
                continue;

            if (exactModifiers)
            {
                if (activeModifiers == step.Modifiers)
                    return true;
            }
            else if ((activeModifiers & step.Modifiers) == step.Modifiers)
            {
                return true;
            }
        }

        return false;
    }

    private static InputModifierMask ReadModifiers(RootKeyboard keyboard)
    {
        var mask = InputModifierMask.None;

        if (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift))
            mask |= InputModifierMask.Shift;

        if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl))
            mask |= InputModifierMask.Control;

        if (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt))
            mask |= InputModifierMask.Alt;

        if (keyboard.IsKeyDown(Keys.LeftSuper) || keyboard.IsKeyDown(Keys.RightSuper))
            mask |= InputModifierMask.Super;

        return mask;
    }
}
