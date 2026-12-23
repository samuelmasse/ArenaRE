namespace ArenaRE;

/// <summary>
/// Input state and 8-direction radial mouse-flick / stick-tilt selection logic for the
/// hold-<c>Tab</c> (KBM) / hold-<c>B</c> or <c>LB</c> (Controller) Quick Menu.
/// </summary>
[App]
public class ModernHudQuickMenuData(AppModernControls modernControls)
{
    /// <summary>Total radial sectors clockwise starting at North (Character).</summary>
    public const int SlotCount = 8;

    private const float MouseFlickSensitivity = 1.15f;
    private const float MaxReticleRadius = 128f;
    private const float CenterDeadzoneRadius = 30f;
    private const float StickDeadzoneSq = 0.16f;

    private static readonly LevelUiAction[] SlotActions =
    [
        LevelUiAction.CharacterSheet,
        LevelUiAction.Logbook,
        LevelUiAction.Automap,
        LevelUiAction.StatusBox,
        LevelUiAction.CampRest,
        LevelUiAction.Pilfer,
        LevelUiAction.CastSpell,
        LevelUiAction.UseItem,
    ];

    private static readonly string[] SlotTitles =
    [
        "CHARACTER",
        "JOURNAL",
        "MAP",
        "STATUS",
        "CAMP",
        "PILFER",
        "MAGIC",
        "USE ITEM",
    ];

    private static readonly int[] SlotHudIcons = [-1, 5, 1, 3, 7, 2, 4, 6];

    private QuickMenuState state = new() { SelectedIndex = -1 };

    /// <summary>Gets whether the hold-to-open radial Quick Menu is currently visible.</summary>
    public bool IsOpen => state.IsOpen;

    /// <summary>Gets the highlighted 0..7 radial sector index, or -1 while inside the center cancel deadzone.</summary>
    public int SelectedIndex => state.SelectedIndex;

    /// <summary>Gets the current live reticle offset from the center of the radial ring.</summary>
    public Vec2 ReticleOffset => state.ReticleOffset;

    /// <summary>Gets the uppercase label for radial sector <paramref name="index"/>.</summary>
    public static string GetSlotTitle(int index) => (uint)index < SlotCount ? SlotTitles[index] : string.Empty;

    /// <summary>Gets the classic HUD icon index for sector <paramref name="index"/>, or -1 for the live player portrait.</summary>
    public static int GetSlotHudIcon(int index) => (uint)index < SlotCount ? SlotHudIcons[index] : -1;

    /// <summary>Opens the radial Quick Menu with no sector pre-selected.</summary>
    public void Open() => Open(-1);

    /// <summary>Opens the radial Quick Menu with <paramref name="selectedIndex"/> highlighted.</summary>
    public void Open(int selectedIndex)
    {
        state.IsOpen = true;
        state.CancelledUntilRelease = false;
        state.SelectedIndex = selectedIndex is >= 0 and < SlotCount ? selectedIndex : -1;

        if (state.SelectedIndex >= 0)
        {
            var angle = state.SelectedIndex * (MathF.Tau / SlotCount);
            state.ReticleOffset = new(MathF.Sin(angle) * (MaxReticleRadius * 0.85f), -MathF.Cos(angle) * (MaxReticleRadius * 0.85f));
        }
        else state.ReticleOffset = Vec2.Zero;
    }

    /// <summary>Closes the Quick Menu and resets the virtual radial cursor.</summary>
    public void Reset()
    {
        state.IsOpen = false;
        state.SelectedIndex = -1;
        state.ReticleOffset = Vec2.Zero;
        state.CancelledUntilRelease = false;
        state.UsedStick = false;
    }

    /// <summary>Updates hold state, accumulates mouse-flick or stick vector, and commits the highlighted sector on release.</summary>
    public LevelUiAction Update(bool canControl, Vec2 mouseDelta, Vec2 leftStick, Vec2 rightStick)
    {
        if (!canControl)
        {
            Reset();
            return LevelUiAction.None;
        }

        var held = modernControls.QuickMenu.IsDown;

        if (state.CancelledUntilRelease)
        {
            if (!held)
                state.CancelledUntilRelease = false;

            return LevelUiAction.None;
        }

        if (!state.IsOpen)
        {
            if (modernControls.QuickMenu.WasPressed)
                Open(-1);

            return LevelUiAction.None;
        }

        if (modernControls.Pause.WasPressed)
        {
            CancelUntilRelease();
            return LevelUiAction.None;
        }

        var direct = PollDirectShortcut();

        if (direct != LevelUiAction.None)
        {
            CancelUntilRelease();
            return direct;
        }

        if (!held)
            return CommitAndReset();

        UpdateRadialPointer(mouseDelta, leftStick, rightStick);
        return LevelUiAction.None;
    }

    private void CancelUntilRelease()
    {
        state.IsOpen = false;
        state.SelectedIndex = -1;
        state.ReticleOffset = Vec2.Zero;
        state.CancelledUntilRelease = true;
    }

    private LevelUiAction CommitAndReset()
    {
        var chosen = state.SelectedIndex is >= 0 and < SlotCount ? SlotActions[state.SelectedIndex] : LevelUiAction.None;
        Reset();
        return chosen;
    }

    /// <summary>Formats the live rebindable shortcut badge for radial sector <paramref name="index"/>.</summary>
    public string ResolveSlotBadge(int index, bool gamepad) => index switch
    {
        0 => modernControls.FormatPrompt(modernControls.CharacterSheet.Id, gamepad, gamepad ? string.Empty : "I"),
        1 => modernControls.FormatPrompt(modernControls.Logbook.Id, gamepad, gamepad ? string.Empty : "J"),
        2 => modernControls.FormatPrompt(modernControls.Automap.Id, gamepad, gamepad ? string.Empty : "M"),
        3 => modernControls.FormatPrompt(modernControls.StatusBox.Id, gamepad, gamepad ? string.Empty : "K"),
        4 => modernControls.FormatPrompt(modernControls.CampRest.Id, gamepad, gamepad ? string.Empty : "T"),
        5 => modernControls.FormatPrompt(modernControls.Pilfer.Id, gamepad, gamepad ? string.Empty : "P"),
        6 => modernControls.FormatPrompt(modernControls.SpellPicker.Id, gamepad, gamepad ? string.Empty : "C"),
        7 => modernControls.FormatPrompt(modernControls.UseItem.Id, gamepad, gamepad ? string.Empty : "U"),
        _ => string.Empty,
    };

    private void UpdateRadialPointer(Vec2 mouseDelta, Vec2 leftStick, Vec2 rightStick)
    {
        if (mouseDelta.LengthSquared > 0f)
        {
            var next = state.ReticleOffset + mouseDelta * MouseFlickSensitivity;
            var dist = next.Length;
            state.ReticleOffset = dist > MaxReticleRadius ? next * (MaxReticleRadius / dist) : next;
        }
        else
        {
            var stick = leftStick.LengthSquared >= rightStick.LengthSquared ? leftStick : rightStick;

            if (stick.LengthSquared >= StickDeadzoneSq)
            {
                var len = stick.Length;
                var scale = len > 1f ? MaxReticleRadius / len : MaxReticleRadius;
                state.ReticleOffset = stick * scale;
                state.UsedStick = true;
            }
            else if (state.UsedStick)
            {
                state.ReticleOffset = Vec2.Zero;
                state.UsedStick = false;
            }
        }

        var mag = state.ReticleOffset.Length;

        if (mag < CenterDeadzoneRadius)
        {
            state.SelectedIndex = -1;
            return;
        }

        var angle = MathF.Atan2(state.ReticleOffset.X, -state.ReticleOffset.Y);

        if (angle < 0f)
            angle += MathF.Tau;

        state.SelectedIndex = (int)MathF.Floor((angle + MathF.PI / 8f) / (MathF.Tau / 8f)) & 7;
    }

    private LevelUiAction PollDirectShortcut()
    {
        if (modernControls.CharacterSheet.WasPressed)
            return LevelUiAction.CharacterSheet;

        if (modernControls.Logbook.WasPressed)
            return LevelUiAction.Logbook;

        if (modernControls.WorldMap.WasPressed)
            return LevelUiAction.WorldMap;

        if (modernControls.Automap.WasPressed || modernControls.MapJournal.WasPressed)
            return LevelUiAction.Automap;

        if (modernControls.StatusBox.WasPressed)
            return LevelUiAction.StatusBox;

        if (modernControls.CampRest.WasPressed)
            return LevelUiAction.CampRest;

        if (modernControls.Pilfer.WasPressed)
            return LevelUiAction.Pilfer;

        if (modernControls.SpellPicker.WasPressed)
            return LevelUiAction.CastSpell;

        if (modernControls.UseItem.WasPressed)
            return LevelUiAction.UseItem;

        return LevelUiAction.None;
    }

    private struct QuickMenuState
    {
        public bool IsOpen;
        public bool CancelledUntilRelease;
        public bool UsedStick;
        public int SelectedIndex;
        public Vec2 ReticleOffset;
    }
}
