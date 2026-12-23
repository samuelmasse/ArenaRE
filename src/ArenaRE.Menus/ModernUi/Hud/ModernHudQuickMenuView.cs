namespace ArenaRE;

/// <summary>
/// Retro-2D hold-<c>Tab</c> / hold-<c>B</c> 8-direction radial Quick Menu overlay:
/// centered Tamriel location/clock hub, live mouse-flick golden reticle, and 8 radial granite cards
/// (Character, Journal, Map, Status, Camp, Pilfer, Magic, Use Item) committed immediately on key release.
/// </summary>
[App]
public class ModernHudQuickMenuView(
    ArenaRetroStyle style,
    ModernHudData hudData,
    ModernHudQuickMenuData data)
{
    private static readonly Vec2[] CardOffsets =
    [
        new(0f, -184f),
        new(204f, -122f),
        new(252f, 0f),
        new(204f, 122f),
        new(0f, 184f),
        new(-204f, 122f),
        new(-252f, 0f),
        new(-204f, -122f),
    ];

    /// <summary>Gets whether the hold-to-open radial Quick Menu is currently visible.</summary>
    public bool IsOpen => data.IsOpen;

    /// <summary>Opens the radial Quick Menu with no sector pre-selected.</summary>
    public void Open() => data.Open();

    /// <summary>Opens the radial Quick Menu with <paramref name="selectedIndex"/> highlighted.</summary>
    public void Open(int selectedIndex) => data.Open(selectedIndex);

    /// <summary>Closes the Quick Menu and resets its radial pointer.</summary>
    public void Reset() => data.Reset();

    /// <summary>Updates hold-and-flick radial selection and returns the committed action on release.</summary>
    public LevelUiAction Update(bool canControl, Vec2 mouseDelta, Vec2 leftStick, Vec2 rightStick) =>
        data.Update(canControl, mouseDelta, leftStick, rightStick);

    /// <summary>Mounts the radial Quick Menu overlay tree under <paramref name="parent"/>.</summary>
    public void Create(EntMut parent)
    {
        Node(parent, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.IsOpen)
            .SizeRelativeV((1f, 1f))
            .ColorV(new(0.02f, 0.02f, 0.03f, 0.42f));
        {
            Node(dim, out var stage)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .OffsetV((0f, -14f))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((736f, 500f));
            {
                BuildCenterHub(stage);

                for (var i = 0; i < ModernHudQuickMenuData.SlotCount; i++)
                    BuildRadialCard(stage, i, CardOffsets[i]);

                BuildReticle(stage);
            }

            BuildFooterBar(dim);
        }
    }

    private void BuildCenterHub(EntMut stage)
    {
        Node(stage, out var hub)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((216f, 108f))
            .PaddingV((12f, 11f, 12f, 11f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(5f);
        style.MarbleSlab(hub);
        {
            Node(hub)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.SelectedIndex >= 0
                    ? FormatSlotTitle(data.SelectedIndex)
                    : hudData.LocationName);

            Node(hub)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 2f))
                .ColorV(ArenaRetroPalette.FiligreeGoldRule);

            Node(hub)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.SelectedIndex >= 0 ? hudData.LocationName : hudData.TimeLabel);

            Node(hub)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 19f))
                .FontV(style.Fonts.Body)
                .FontSizeV(13)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.GoldText)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.SelectedIndex >= 0 ? hudData.TimeLabel : hudData.DateLabel);
        }
    }

    private void BuildRadialCard(EntMut stage, int index, Vec2 offset)
    {
        Node(stage, out var card)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .OffsetV(offset)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((184f, 66f))
            .PaddingV((8f, 8f, 10f, 8f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(9f);
        style.GranitePanel(card, addRivets: false);
        ArenaRetroStyle.AddReactiveSolidBorder(
            card,
            () => data.SelectedIndex == index
                ? ArenaRetroPalette.FocusGoldLight
                : ArenaRetroPalette.Black,
            3f);
        {
            BuildSlotIcon(card, index);

            Node(card, out var labels)
                .SizeRelativeV((0f, 1f))
                .SizeV((111f, 0f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(4f);
            {
                Node(labels)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 22f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(14)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorF(() => data.SelectedIndex == index
                        ? ArenaRetroPalette.FocusText
                        : index == 5 && hudData.IsPilferingArmed
                            ? ArenaRetroPalette.BrightGold
                            : ArenaRetroPalette.GoldText)
                    .TextShadowOffsetV((1f, 1f))
                    .TextShadowColorV(ArenaRetroPalette.Black)
                    .TextF(() => FormatSlotTitle(index));

                BuildShortcutTag(labels, index);
            }
        }
    }

    private void BuildSlotIcon(EntMut parent, int index)
    {
        Node(parent, out var frame)
            .AlignmentV(Alignment.Vertical)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((46f, 44f))
            .ColorV(ArenaRetroPalette.Black);
        ArenaRetroStyle.AddSolidBorder(frame, ArenaRetroPalette.SlotGoldBorder, 2f);
        {
            var iconIdx = ModernHudQuickMenuData.GetSlotHudIcon(index);
            Node(frame)
                .SizeRelativeV((1f, 1f))
                .TextureMarginV((2f, 2f, 2f, 2f))
                .TextureF(() => iconIdx < 0
                    ? hudData.PortraitTex
                    : style.Sprites.GetHudButton(iconIdx, hudData.CanCastSpells));
        }
    }

    private void BuildShortcutTag(EntMut parent, int index)
    {
        Node(parent, out var cap)
            .IsDisabledF(() => data.ResolveSlotBadge(index, hudData.IsGamepadActive).Length == 0)
            .SizeRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, 19f))
            .TextPaddingV((7f, 0f, 7f, 0f))
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .FontV(style.Fonts.Glyph)
            .FontSizeV(12)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.GoldText)
            .TextF(() => data.ResolveSlotBadge(index, hudData.IsGamepadActive));
        ArenaRetroStyle.AddSolidBorder(cap, ArenaRetroPalette.SlotGoldBorder, 1.5f);
    }

    private void BuildReticle(EntMut stage)
    {
        Node(stage, out var dot)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .OffsetF(() => data.ReticleOffset)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((14f, 14f))
            .ColorF(() => data.SelectedIndex >= 0
                ? ArenaRetroPalette.FocusGoldLight
                : ArenaRetroPalette.MutedGold);
        ArenaRetroStyle.AddSolidBorder(dot, ArenaRetroPalette.Black, 2f);
    }

    private void BuildFooterBar(EntMut dim)
    {
        Node(dim, out var bar)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
            .OffsetV((-38f, -18f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((14f, 4f, 14f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(14f);
        style.GranitePanel(bar, addRivets: false);
        {
            Node(bar, out var kbm)
                .IsDisabledF(() => hudData.IsGamepadActive)
                .SizeRelativeV(Vec2.Zero)
                .SizeInnerSumRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(14f);
            {
                style.AddKeycapPrompt(kbm, "Move Mouse", "Select");
                style.AddKeycapPrompt(kbm, "Release Tab", "Open");
                style.AddKeycapPrompt(kbm, "Esc", "Cancel");
            }

            Node(bar, out var pad)
                .IsDisabledF(() => !hudData.IsGamepadActive)
                .SizeRelativeV(Vec2.Zero)
                .SizeInnerSumRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(14f);
            {
                style.AddGamepadPrompt(pad, "LS", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Select");
                style.AddGamepadPrompt(pad, "Center LS", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Cancel");
                style.AddGamepadPrompt(pad, "Release", ArenaRetroPalette.PadBRed, Vec4.One, "Open");
            }
        }
    }

    private string FormatSlotTitle(int index) =>
        index == 5 && hudData.IsPilferingArmed ? "PILFER: ON" : ModernHudQuickMenuData.GetSlotTitle(index);
}
