namespace ArenaRE;

/// <summary>
/// Retro 2D 8-action HUD radial wheel opened while holding <c>LB</c> in Modern UI mode,
/// mirroring the exact 8 classic <c>P1.IMG</c> stone action buttons around a riveted granite hub.
/// </summary>
[App]
public class ModernHudWheelView(ArenaRetroStyle style, ModernHudData hudData)
{
    private const float WheelSize = 420f;
    private const float RingRadius = 152f;

    private static readonly LevelUiAction[] SliceActions =
    [
        LevelUiAction.ToggleWeapon,
        LevelUiAction.Automap,
        LevelUiAction.Pilfer,
        LevelUiAction.StatusBox,
        LevelUiAction.CastSpell,
        LevelUiAction.Logbook,
        LevelUiAction.UseItem,
        LevelUiAction.CampRest,
    ];

    private static readonly string[] SliceNames =
    [
        "DRAW / SHEATHE",
        "LOCAL AUTOMAP",
        "PILFER / LOCKPICK",
        "STATUS SUMMARY",
        "CAST SPELL",
        "QUEST JOURNAL",
        "USE ITEM",
        "CAMP / REST",
    ];

    private WheelState state = new() { SelectedIndex = -1 };

    /// <summary>Gets whether the 8-action HUD radial wheel is currently open.</summary>
    public bool IsOpen => state.IsOpen;

    /// <summary>Gets the currently highlighted 0..7 wheel slice, or -1 if centered/none.</summary>
    public int SelectedIndex => state.SelectedIndex;

    /// <summary>Updates wheel visibility and Left-Stick sector selection, returning a committed action on release.</summary>
    public LevelUiAction Update(bool holdDown, Vec2 stick)
    {
        if (holdDown)
        {
            if (!state.IsOpen)
            {
                state.IsOpen = true;
                state.SelectedIndex = -1;
            }

            if (stick.LengthSquared >= 0.18f)
            {
                var angle = MathF.Atan2(stick.X, -stick.Y);

                if (angle < 0f)
                    angle += MathF.Tau;

                state.SelectedIndex = (int)MathF.Floor((angle + MathF.PI / 8f) / (MathF.Tau / 8f)) & 7;
            }

            return LevelUiAction.None;
        }

        if (!state.IsOpen)
            return LevelUiAction.None;

        var chosen = state.SelectedIndex is >= 0 and < 8 ? SliceActions[state.SelectedIndex] : LevelUiAction.None;
        Reset();
        return chosen;
    }

    /// <summary>Closes the wheel and clears any active selection.</summary>
    public void Reset()
    {
        state.IsOpen = false;
        state.SelectedIndex = -1;
    }

    /// <summary>Mounts the radial wheel overlay node under <paramref name="parent"/>.</summary>
    public void Create(EntMut parent)
    {
        Node(parent, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => !state.IsOpen)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var container)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((WheelSize, WheelSize));
            {
                BuildCenterHub(container);

                for (var i = 0; i < 8; i++)
                    BuildSliceButton(container, i);
            }

            BuildFooterBar(dim);
        }
    }

    private void BuildCenterHub(EntMut container)
    {
        Node(container, out var hub)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((176f, 82f))
            .PaddingV((10f, 10f, 10f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(4f);
        style.GranitePanel(hub, addRivets: true);
        {
            Node(hub)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.GoldText)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextV("ACTION WHEEL");

            Node(hub)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Body)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => state.SelectedIndex is >= 0 and < 8 ? SliceNames[state.SelectedIndex] : "TILT STICK");
        }
    }

    private void BuildSliceButton(EntMut container, int index)
    {
        var angle = index * (MathF.Tau / 8f);
        var ox = MathF.Round(MathF.Sin(angle) * RingRadius);
        var oy = MathF.Round(-MathF.Cos(angle) * RingRadius);
        var action = SliceActions[index];

        Node(container, out var frame)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .OffsetV((ox, oy))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((76f, 68f))
            .PaddingV((6f, 6f, 6f, 6f))
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .OnClickF(() =>
            {
                hudData.Play?.EnqueueModernUiAction(action);
                Reset();
            });
        style.GranitePanel(frame, addRivets: false);
        ArenaRetroStyle.AddReactiveSolidBorder(
            frame,
            () => state.SelectedIndex == index || frame.IsHoveredR
                ? ArenaRetroPalette.FocusGoldLight
                : ArenaRetroPalette.Black,
            3f);
        {
            Node(frame)
                .SizeRelativeV((1f, 1f))
                .TextureF(() => style.Sprites.GetHudButton(index, hudData.CanCastSpells));
        }
    }

    private void BuildFooterBar(EntMut dim)
    {
        Node(dim, out var bar)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
            .OffsetV((0f, -28f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .PaddingV((16f, 6f, 16f, 6f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(14f);
        style.GranitePanel(bar, addRivets: false);
        {
            style.AddGamepadPrompt(bar, "LS", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Choose");
            style.AddGamepadPrompt(bar, "LB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Release to Activate");
        }
    }

    private struct WheelState
    {
        public bool IsOpen;
        public int SelectedIndex;
    }
}
