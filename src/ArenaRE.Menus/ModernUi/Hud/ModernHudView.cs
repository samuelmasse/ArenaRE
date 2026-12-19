namespace ArenaRE;

/// <summary>
/// Full-screen crisp retro 2D Modern Gameplay HUD mounted over the 100%-height Vulkan 3D scene:
/// top-center skull compass + location/time, left 2x4 original stone dock, top-right held keys chip,
/// bottom-left veined dark-indigo marble log, bottom-right riveted granite portrait + flat vertical bars,
/// and dynamic controller-only prompt badge.
/// </summary>
[App]
public class ModernHudView(
    ArenaRetroStyle style,
    ModernHudData data,
    ModernHudWheelView wheelView,
    RootMouse mouse)
{
    private const float BarMaxHeight = 82f;

    /// <summary>Refreshes cached HUD snapshot values and dynamic sprites from <paramref name="play"/>.</summary>
    public void Update(LevelPlayState play, AppRenderSettings renderSettings, double delta) =>
        data.Update(play, renderSettings, delta);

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
            BuildCenterCrosshair(hudRoot);
            BuildTopRightKeyChip(hudRoot);
            BuildLeftButtonDock(hudRoot);
            BuildBottomLeftLog(hudRoot);
            BuildControllerHintBadge(hudRoot);
            BuildBottomRightPortraitPlaque(hudRoot);
            wheelView.Create(hudRoot);
        }

        return hudRoot;
    }

    private void BuildTopCompass(EntMut parent)
    {
        Node(parent, out var wrap)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.CompassVisible)
            .AlignmentV(Alignment.Top | Alignment.Horizontal)
            .OffsetV((0f, 8f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((340f, 108f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(2f);
        {
            Node(wrap)
                .SizeWeightTypeV(SizeWeightType.Self)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((152f, 76f))
                .TextureF(() => data.CompassTex);

            Node(wrap)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.LocationLabel);
        }
    }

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
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.HeldKeyLabel);
        }
    }

    private void BuildLeftButtonDock(EntMut parent)
    {
        Node(parent, out var dock)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Left | Alignment.Vertical)
            .OffsetV((16f, -20f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((129f, 223f))
            .PaddingV((8f, 8f, 8f, 8f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(5f);
        style.GranitePanel(dock, addRivets: false);
        {
            for (var row = 0; row < 4; row++)
            {
                Node(dock, out var rowNode)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 48f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSpacingV(5f);
                {
                    AddDockButton(rowNode, row * 2);
                    AddDockButton(rowNode, row * 2 + 1);
                }
            }
        }
    }

    private void AddDockButton(EntMut rowNode, int index)
    {
        var action = ModernHudData.DockActions[index];
        var rightAction = index == 1
            ? LevelUiAction.WorldMap
            : index == 4 ? LevelUiAction.RecastLastSpell : action;
        Node(rowNode, out var btn)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((54f, 48f))
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureF(() => style.Sprites.GetHudButton(index, data.CanCastSpells))
            .TooltipV(ModernHudData.DockTooltips[index])
            .OnClickF(() => data.Play?.EnqueueModernUiAction(action))
            .OnUpdateF(() =>
            {
                if (btn.IsHoveredR && mouse.IsSecondaryPressed())
                    data.Play?.EnqueueModernUiAction(rightAction);
            });

        ArenaRetroStyle.AddReactiveSolidBorder(
            btn,
            () => (index == 0 && data.IsWeaponDrawn) || btn.IsHoveredR
                ? ArenaRetroPalette.FocusGoldLight
                : ArenaRetroPalette.Black,
            2f);
    }

    private void BuildBottomLeftLog(EntMut parent)
    {
        Node(parent, out var logBox)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.Log.IsVisible)
            .AlignmentV(Alignment.Bottom | Alignment.Left)
            .OffsetV((18f, -16f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((620f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((18f, 12f, 18f, 12f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(4f);
        style.MarbleSlab(logBox);
        {
            Node(logBox)
                .IsDisabledF(() => data.Log.PreviousLine.Length == 0)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.DimLogGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.Log.PreviousLine);

            Node(logBox)
                .SizeRelativeV((1f, 0f))
                .SizeTextRelativeV((0f, 1f))
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.Log.CurrentLine);
        }
    }

    private void BuildControllerHintBadge(EntMut parent)
    {
        Node(parent, out var badge)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.IsGamepadActive || !data.ShowCrosshair)
            .AlignmentV(Alignment.Bottom | Alignment.Right)
            .OffsetV((-18f, -180f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((12f, 5f, 12f, 5f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(12f);
        style.GranitePanel(badge, addRivets: false);
        {
            style.AddGamepadPrompt(badge, "LB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Wheel");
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
                .IsSelectableV(true)
                .CursorF(() => CursorShape.Hand)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextPaddingV((10f, 0f, 8f, 0f))
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.PlayerName)
                .OnClickF(() => data.Play?.EnqueueModernUiAction(LevelUiAction.CharacterSheet));
            style.GoldFramedBox(nameBox, () => nameBox.IsHoveredR);

            Node(plaque, out var body)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 92f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(10f);
            {
                Node(body, out var portFrame)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((112f, 92f))
                    .ColorV(ArenaRetroPalette.Black)
                    .IsSelectableV(true)
                    .CursorF(() => CursorShape.Hand)
                    .TooltipV("Character Sheet & Equipment")
                    .OnClickF(() => data.Play?.EnqueueModernUiAction(LevelUiAction.CharacterSheet));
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
                    AddVerticalVitalBar(bars, () => data.FatigueFrac, ArenaRetroPalette.FatigueGreen, "Fatigue");
                    AddVerticalVitalBar(bars, () => data.HealthFrac, ArenaRetroPalette.HealthRed, "Health");
                    AddVerticalVitalBar(bars, () => data.SpellFrac, ArenaRetroPalette.SpellBlue, "Spell Points");
                }
            }
        }
    }

    private void AddVerticalVitalBar(EntMut parent, Func<float> fraction, Vec4 fillColor, string tooltip)
    {
        Node(parent, out var slot)
            .SizeRelativeV((0f, 1f))
            .SizeV((24f, 0f))
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .TooltipV(tooltip);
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
