namespace ArenaRE;

/// <summary>
/// Tracks whether Modern UI menus should display a keyboard/controller focus highlight
/// versus pure mouse-hover highlighting, preventing default-selected and dual-highlight artifacts on KBM.
/// </summary>
[App]
public class ModernMenuFocus(
    AppModernControls modernControls,
    RootMouse mouse,
    RootUiCursor uiCursor)
{
    private const float PointerMoveThresholdSq = 4f;

    private FocusModeState state;

    /// <summary>Gets whether a gamepad is currently driving Modern UI navigation.</summary>
    public bool IsGamepadActive => state.IsGamepadActive;

    /// <summary>Gets the resolved gamepad button glyph style honoring manual prompt preference overrides.</summary>
    public GamepadGlyphStyle ActiveGlyphStyle =>
        modernControls.Actions.Devices.ResolveGlyphStyle(modernControls.Actions.Settings.Gamepad.GlyphPreference);

    /// <summary>Gets whether keyboard or gamepad focus highlights should currently render instead of pointer hover.</summary>
    public bool ShowFocusHighlight => state.IsGamepadActive || state.KeyboardNavActive;

    /// <summary>Gets whether keyboard navigation just engaged on the current tick from pointer mode.</summary>
    public bool JustActivatedKeyboardNav => state.JustActivatedKeyboardNav;

    /// <summary>Updates pointer vs keyboard/gamepad navigation state once per frame before menu views poll controls.</summary>
    public void Update()
    {
        state.JustActivatedKeyboardNav = false;
        var devices = modernControls.Actions.Devices;
        var isGamepad = devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        state.IsGamepadActive = isGamepad;
        var pos = mouse.Position;

        if (isGamepad)
        {
            state.KeyboardNavActive = false;
            state.LastMousePos = pos;
            state.HasLastMousePos = true;
            return;
        }

        var pointerMoved = state.HasLastMousePos && (pos - state.LastMousePos).LengthSquared >= PointerMoveThresholdSq;
        var pointerActed = devices.HasPointerActivity
            || pointerMoved
            || mouse.IsMainDown()
            || mouse.IsSecondaryDown()
            || mouse.Wheel != Vec2.Zero;

        if (pointerMoved || !state.HasLastMousePos)
        {
            state.LastMousePos = pos;
            state.HasLastMousePos = true;
        }

        var kbdNavActed = modernControls.MenuNavigate.DigitalStep != Vec2i.Zero
            || modernControls.MenuAdjust.DigitalStep != 0;

        if (kbdNavActed)
        {
            state.JustActivatedKeyboardNav = !state.KeyboardNavActive;
            state.KeyboardNavActive = true;
        }
        else if (pointerActed)
        {
            state.KeyboardNavActive = false;
        }
    }

    /// <summary>Explicitly engages keyboard focus highlighting (for example when Q/E switches focus columns).</summary>
    public void ActivateKeyboardNavigation()
    {
        if (state.IsGamepadActive || state.KeyboardNavActive)
            return;

        state.KeyboardNavActive = true;
        state.JustActivatedKeyboardNav = true;
    }

    /// <summary>Clears keyboard focus highlighting when returning to gameplay or unmounting Modern UI.</summary>
    public void ClearKeyboardNavigation()
    {
        state.KeyboardNavActive = false;
        state.JustActivatedKeyboardNav = false;
    }

    /// <summary>Steps a wrapping linear index, landing on the first or last item when keyboard navigation just activated.</summary>
    public int StepWrapping(int current, int delta, int count)
    {
        if (count <= 0 || delta == 0)
            return current;

        if (state.JustActivatedKeyboardNav)
            return delta > 0 ? 0 : count - 1;

        return (current + delta + count) % count;
    }

    /// <summary>Steps a clamped linear index, landing on the first or last item when keyboard navigation just activated.</summary>
    public int StepClamped(int current, int delta, int count)
    {
        if (count <= 0 || delta == 0)
            return current;

        if (state.JustActivatedKeyboardNav)
            return delta > 0 ? 0 : count - 1;

        return Math.Clamp(current + delta, 0, count - 1);
    }

    /// <summary>Steps a list scroll selection, landing on the first or last visible row on initial keyboard nav.</summary>
    public bool StepList(ref ModernListScroll scroll, int deltaY)
    {
        if (scroll.TotalCount <= 0 || deltaY == 0)
            return false;

        if (state.JustActivatedKeyboardNav)
        {
            scroll.SelectedSlot = deltaY > 0 ? 0 : Math.Max(0, scroll.VisibleCount - 1);
            return true;
        }

        return scroll.StepSelection(deltaY);
    }

    private struct FocusModeState
    {
        public Vec2 LastMousePos;
        public bool HasLastMousePos;
        public bool IsGamepadActive;
        public bool KeyboardNavActive;
        public bool JustActivatedKeyboardNav;
    }
}
