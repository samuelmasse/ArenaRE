namespace ArenaRE;

/// <summary>
/// Clean retro-2D Modern Gameplay HUD mounted over the 100%-height Vulkan 3D scene:
/// compact top-center skull compass, top-right held keys chip, live Classic-timed message channels,
/// Mount &amp; Blade directional crosshair pip, bottom-right riveted granite portrait + vital bars
/// with compact active-state chips directly above it, and hold-<c>Tab</c> / <c>B</c> radial Quick Menu.
/// </summary>
[App]
public class ModernHudView(
    ArenaRetroStyle style,
    ModernHudData data,
    ModernHudQuickMenuView quickMenuView)
{
    private const float BarMaxHeight = 82f;

    /// <summary>Refreshes cached HUD snapshot values and dynamic sprites from <paramref name="play"/>.</summary>
    public void Update(LevelPlayState play, AppRenderSettings renderSettings, double delta) =>
        data.Update(play, renderSettings, delta);

    /// <summary>Refreshes cached HUD snapshot values and dynamic sprites with overlay visibility flags.</summary>
    public void Update(
        LevelPlayState play,
        AppRenderSettings renderSettings,
        double delta,
        bool overlayActive,
        bool suppressMessages) =>
        data.Update(play, renderSettings, delta, overlayActive, suppressMessages);

    /// <summary>Refreshes cached HUD snapshot values, dynamic sprites, and melee directional pip state.</summary>
    public void Update(
        LevelPlayState play,
        AppRenderSettings renderSettings,
        double delta,
        bool overlayActive,
        bool suppressMessages,
        bool hasMeleeDirection,
        Vec2 meleeDirectionOffset) =>
        data.Update(play, renderSettings, delta, overlayActive, suppressMessages, hasMeleeDirection, meleeDirectionOffset);

    /// <summary>Clears transient HUD state when leaving live gameplay.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern Gameplay HUD root node under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var hudRoot)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            BuildTopCompass(hudRoot);
            BuildMessageOverlays(hudRoot);
            BuildCenterCrosshair(hudRoot);
            BuildTopRightKeyChip(hudRoot);
            BuildControllerHintBadge(hudRoot);
            ModernHudStatusChips.Build(hudRoot, style, data);
            BuildBottomRightPortraitPlaque(hudRoot);
            quickMenuView.Create(hudRoot);
        }

        return hudRoot;
    }

    private void BuildTopCompass(EntMut parent) =>
        Node(parent)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.CompassVisible)
            .AlignmentV(Alignment.Top | Alignment.Horizontal)
            .OffsetV((0f, 4f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((112f, 56f))
            .TextureF(() => data.CompassTex);

    private void BuildCenterCrosshair(EntMut parent)
    {
        Node(parent, out var dot)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.ShowCrosshair)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((6f, 6f))
            .ColorV(ArenaRetroPalette.FocusText);
        ArenaRetroStyle.AddSolidBorder(dot, ArenaRetroPalette.Black, 1.5f);

        Node(parent, out var dirPip)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.ShowMeleePip)
            .AlignmentV(Alignment.Center)
            .OffsetF(() => data.MeleeDirectionOffset)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((5f, 5f))
            .ColorV(ArenaRetroPalette.FocusGoldLight);
        ArenaRetroStyle.AddSolidBorder(dirPip, ArenaRetroPalette.Black, 1.5f);
    }

    private void BuildTopRightKeyChip(EntMut parent)
    {
        Node(parent, out var chip)
            .IsFloatingV(true)
            .IsDisabledF(() => data.HeldKeyLabel.Length == 0)
            .AlignmentV(Alignment.Top | Alignment.Right)
            .OffsetV((-18f, 16f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .PaddingV((14f, 6f, 16f, 6f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(10f);
        style.GranitePanel(chip, addRivets: false);
        {
            Node(chip, out var gem)
                .SizeWeightTypeV(SizeWeightType.Self)
                .AlignmentV(Alignment.Vertical)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((12f, 12f))
                .ColorF(() => data.HeldKeyColor);
            ArenaRetroStyle.AddSolidBorder(gem, ArenaRetroPalette.Black, 2f);

            Node(chip)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .AlignmentV(Alignment.Vertical)
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ClassicYellow)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.HeldKeyLabel);
        }
    }

    private void BuildMessageOverlays(EntMut parent)
    {
        var top = CreateBannerStack(
            parent, () => data.SuppressMessages || !data.Log.HasTopMessage, Alignment.Top | Alignment.Horizontal, (0f, 68f), 780f);
        AddBannerText(top, () => data.Log.TopAlertMessage, ArenaRetroPalette.HudAlertRed, 22, null);
        AddBannerText(top, () => data.Log.TopNoticeMessage, ArenaRetroPalette.ClassicYellow, 20, null);

        var bot = CreateBannerStack(
            parent, () => data.SuppressMessages || !data.Log.HasBottomMessage, Alignment.Bottom | Alignment.Horizontal, (-38f, -20f), 720f);
        AddBannerText(bot, () => data.Log.BottomNarrativeMessage, ArenaRetroPalette.NarrativeAmber, 22, null);
        AddBannerText(
            bot,
            () => data.Log.BottomEffectMessage,
            ArenaRetroPalette.ClassicYellow,
            20,
            () => data.Log.BottomNarrativeMessage.Length > 0);
    }

    private static EntMut CreateBannerStack(EntMut parent, Func<bool> hidden, Alignment align, Vec2 offset, float width)
    {
        Node(parent, out var wrap)
            .IsFloatingV(true)
            .IsDisabledF(hidden)
            .AlignmentV(align)
            .OffsetF(() => ModernResponsiveLayout.FitBottomDockOffset(parent, width, offset.X, offset.Y))
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitWidth(parent, width, 0f, 48f))
            .SizeInnerSumRelativeV((0f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(4f);
        return wrap;
    }

    private void AddBannerText(EntMut parent, Func<string> text, Vec4 color, int fontSize, Func<bool>? extraHide) =>
        Node(parent)
            .IsDisabledF(() => text().Length == 0 || (extraHide != null && extraHide()))
            .SizeRelativeV((1f, 0f))
            .SizeTextRelativeV((0f, 1f))
            .TextWrapV(true)
            .FontV(style.Fonts.Body)
            .FontSizeV(fontSize)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(color)
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black)
            .TextF(() => text());

    private void BuildControllerHintBadge(EntMut parent)
    {
        Node(parent, out var badge)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.IsGamepadActive || !data.ShowCrosshair)
            .AlignmentV(Alignment.Bottom | Alignment.Left)
            .OffsetV((18f, -16f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((12f, 5f, 12f, 5f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(12f);
        style.GranitePanel(badge, addRivets: false);
        {
            style.AddGamepadPrompt(badge, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Hold Menu");
            style.AddGamepadPrompt(badge, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Draw");
        }
    }

    private void BuildBottomRightPortraitPlaque(EntMut parent)
    {
        Node(parent, out var plaque)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Right)
            .OffsetV((-18f, -16f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((236f, 156f))
            .PaddingV((12f, 12f, 12f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(8f);
        style.GranitePanel(plaque, addRivets: true);
        {
            Node(plaque, out var nameBox)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 30f))
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextPaddingV((10f, 0f, 8f, 0f))
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ClassicYellow)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.PlayerName);
            style.GoldFramedBox(nameBox, () => false);

            Node(plaque, out var body)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 92f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(10f);
            {
                Node(body, out var portFrame)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((112f, 92f))
                    .ColorV(ArenaRetroPalette.Black);
                ArenaRetroStyle.AddSolidBorder(portFrame, ArenaRetroPalette.SlotGoldBorder, 2f);
                {
                    Node(portFrame)
                        .SizeRelativeV((1f, 1f))
                        .TextureMarginV((2f, 2f, 2f, 2f))
                        .TextureF(() => data.PortraitTex);
                }

                Node(body, out var bars)
                    .SizeRelativeV((0f, 1f))
                    .SizeV((86f, 0f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSpacingV(7f);
                {
                    AddVerticalVitalBar(bars, () => data.FatigueFrac, ArenaRetroPalette.FatigueGreen);
                    AddVerticalVitalBar(bars, () => data.HealthFrac, ArenaRetroPalette.HealthRed);
                    AddVerticalVitalBar(bars, () => data.SpellFrac, ArenaRetroPalette.SpellBlue);
                }
            }
        }
    }

    private static void AddVerticalVitalBar(EntMut parent, Func<float> fraction, Vec4 fillColor)
    {
        Node(parent, out var slot)
            .SizeRelativeV((0f, 1f))
            .SizeV((24f, 0f))
            .ColorV(ArenaRetroPalette.RecessedBlack);
        ArenaRetroStyle.AddSolidBorder(slot, ArenaRetroPalette.SlotGoldBorder, 2f);
        {
            Node(slot)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
                .OffsetV((0f, -4f))
                .SizeRelativeV((1f, 0f))
                .SizeF(() => (-8f, MathF.Round(BarMaxHeight * fraction())))
                .ColorV(fillColor);
        }
    }
}
