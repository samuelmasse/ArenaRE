namespace ArenaRE;

/// <summary>
/// Retro-2D Modern Escape Menu (<c>OP.IMG</c>) over dimmed live 3D:
/// riveted granite left menu slab with carved stone ARENA logo and 7 chiseled stone buttons,
/// right Quick Options slab with authentic gold volume triangles and green segmented detail bar,
/// and Quit Confirmation overlay.
/// </summary>
[App]
public class ModernEscapeView(ArenaRetroStyle style, ModernEscapeData data)
{
    /// <summary>Refreshes audio/detail settings and polls Modern controls.</summary>
    public void Update(LevelPlayState play) => data.Update(play, true);

    /// <summary>Refreshes audio/detail settings and optionally polls Modern controls.</summary>
    public void Update(LevelPlayState play, bool pollInput) => data.Update(play, pollInput);

    /// <summary>Clears cached Escape Menu state on unmount.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern Escape Menu overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var dim)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var shell)
                .IsFloatingV(true)
                .IsDisabledF(() => data.IsQuitConfirm)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitSize(dim, 940f, 560f, 32f, 32f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            {
                Node(shell, out var cols)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(22f);
                {
                    BuildLeftMenuSlab(cols);
                    BuildRightQuickOptionsSlab(cols);
                }

                BuildFooterBar(shell);
            }

            BuildQuitConfirmOverlay(dim);
        }

        return dim;
    }

    private void BuildLeftMenuSlab(EntMut cols)
    {
        Node(cols, out var left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0.48f, 1f))
            .PaddingV((24f, 18f, 24f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(8f);
        style.GranitePanel(left, addRivets: true);
        {
            Node(left)
                .SizeRelativeV(Vec2.Zero)
                .AlignmentV(Alignment.Horizontal)
                .SizeV((286f, 66f))
                .TextureF(() => style.Sprites.ArenaLogo);

            for (var i = 0; i < ModernEscapeData.ButtonCount; i++)
            {
                var idx = i;
                var isDanger = i == ModernEscapeData.ButtonCount - 1;
                Node(left, out var btn)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 46f))
                    .TextV(ModernEscapeData.GetLabel(idx))
                    .OnClickF(() => data.ActivateButton(idx));
                style.StoneButton(btn, idx, () => !data.IsQuickOptionsFocused && data.SelectedIndex == idx, isDanger: isDanger);
            }
        }
    }

    private void BuildRightQuickOptionsSlab(EntMut cols)
    {
        Node(cols, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((24f, 20f, 24f, 20f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(14f);
        style.GranitePanel(right, addRivets: true);
        {
            Node(right)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 32f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(22)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextV("QUICK OPTIONS");

            BuildVolumeRow(right, 0, "SOUND VOLUME", () => data.SfxText, data.StepSfx);
            BuildVolumeRow(right, 1, "MUSIC VOLUME", () => data.MusicText, data.StepMusic);
            BuildDetailMeterRow(right, 2);

            AddQuickToggleRow(right, 3, "3D RENDERER", () => data.RendererText, 0);
            AddQuickToggleRow(right, 4, "UI STYLE", () => data.UiModeText, 1);
            AddQuickToggleRow(right, 5, "MUSIC SYNTH", () => data.SynthText, 2);
        }
    }

    private void BuildVolumeRow(EntMut right, int quickIdx, string title, Func<string> value, Action<int> step)
    {
        Node(right, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 52f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => IsQuickRowFocused(quickIdx) ? ArenaRetroPalette.FocusText : ArenaRetroPalette.GoldText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextV(title);

            AddTriangleBtn(row, isUp: false, () => step(-1));

            Node(row, out var numBox)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((64f, 44f))
                .AlignmentV(Alignment.Vertical)
                .FontV(style.Fonts.Mono)
                .FontSizeV(24)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ArenaGreen)
                .TextF(() => value());
            style.GoldFramedBox(numBox, () => IsQuickRowFocused(quickIdx));

            AddTriangleBtn(row, isUp: true, () => step(1));
        }
    }

    private void AddTriangleBtn(EntMut row, bool isUp, Action onClick)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((44f, 44f))
            .AlignmentV(Alignment.Vertical)
            .PaddingV((8f, 8f, 8f, 8f))
            .OnClickF(onClick);
        style.StoneButton(btn, isUp ? 1 : 0, () => false, isDanger: false);
        {
            Node(btn)
                .SizeRelativeV((1f, 1f))
                .TextureF(() => isUp ? style.Sprites.GoldTriangleUp : style.Sprites.GoldTriangleDown);
        }
    }

    private void BuildDetailMeterRow(EntMut right, int quickIdx)
    {
        Node(right, out var wrap)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 70f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(6f);
        {
            Node(wrap)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => IsQuickRowFocused(quickIdx) ? ArenaRetroPalette.FocusText : ArenaRetroPalette.GoldText)
                .TextF(() => $"DETAIL DISTANCE  ({data.DetailText} RINGS)");

            Node(wrap, out var barRow)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 40f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                AddDetailStepBtn(barRow, "-", 0, () => data.StepDetail(-1));

                Node(barRow, out var meter)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .ColorV(ArenaRetroPalette.RecessedBlack)
                    .PaddingV((6f, 6f, 6f, 6f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(4f);
                ArenaRetroStyle.AddReactiveSolidBorder(
                    meter,
                    () => IsQuickRowFocused(quickIdx) ? ArenaRetroPalette.FocusGoldLight : ArenaRetroPalette.SlotGoldBorder,
                    2f);
                {
                    for (var i = 0; i < 10; i++)
                    {
                        var seg = i + 1;
                        Node(meter)
                            .SizeRelativeV((0f, 1f))
                            .SizeWeightV(1f)
                            .ColorF(() => seg <= data.DetailSegments
                                ? ArenaRetroPalette.ArenaGreen
                                : new(0.10f, 0.12f, 0.14f, 1f));
                    }
                }

                AddDetailStepBtn(barRow, "+", 1, () => data.StepDetail(1));
            }
        }
    }

    private void AddDetailStepBtn(EntMut row, string label, int stagger, Action onClick)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((42f, 40f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
    }

    private void AddQuickToggleRow(EntMut right, int quickIdx, string label, Func<string> value, int kind)
    {
        Node(right, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 42f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => IsQuickRowFocused(quickIdx) ? ArenaRetroPalette.FocusText : ArenaRetroPalette.GoldText)
                .TextV(label);

            Node(row, out var btn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((176f, 40f))
                .TextF(() => value())
                .OnClickF(() => data.ToggleQuickOption(kind));
            style.StoneButton(btn, kind + 2, () => IsQuickRowFocused(quickIdx), isDanger: false);
            btn.Mutate().FontSizeV(15);
        }
    }

    private bool IsQuickRowFocused(int quickIdx) =>
        style.ShowFocusHighlight && data.IsQuickOptionsFocused && data.QuickOptionIndex == quickIdx;

    private void BuildFooterBar(EntMut shell)
    {
        Node(shell, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((14f, 5f, 14f, 5f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        style.GranitePanel(footer, addRivets: false);
        {
            Node(footer, out var kbm)
                .IsDisabledF(() => data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddKeycapPrompt(kbm, "Q / E", "Quick Options");
                style.AddKeycapPrompt(kbm, "Enter", "Select / Toggle");
                style.AddKeycapPrompt(kbm, "Esc", "Resume Game");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddGamepadPrompt(pad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Quick Options");
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Select");
                style.AddGamepadPrompt(pad, "B / Start", ArenaRetroPalette.PadBRed, Vec4.One, "Resume");
            }
        }
    }

    private void BuildQuitConfirmOverlay(EntMut dim)
    {
        Node(dim, out var box)
            .IsFloatingV(true).IsDisabledF(() => !data.IsQuitConfirm).AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((500f, 228f))
            .PaddingV((28f, 24f, 28f, 22f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        style.OrnateMarbleWindow(box, tealVariant: false);
        {
            Node(box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 32f))
                .FontV(style.Fonts.Heading).FontSizeV(22).TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold).TextV("EXIT ARENA?");

            Node(box).SizeRelativeV((1f, 0f)).SizeWeightV(1f)
                .FontV(style.Fonts.Body).FontSizeV(19).TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText).TextV("Return to desktop? Any unsaved progress will be lost.");

            Node(box, out var row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(14f);
            {
                Node(row, out var yesBtn).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "EXIT GAME (A)" : "EXIT GAME [Enter]").OnClickF(() => data.ConfirmQuit(true));
                style.StoneButton(yesBtn, 0, () => true, isDanger: true);

                Node(row, out var noBtn).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]").OnClickF(() => data.ConfirmQuit(false));
                style.StoneButton(noBtn, 1, () => false, isDanger: false);
            }
        }
    }
}
