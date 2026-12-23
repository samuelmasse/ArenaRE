namespace ArenaRE;

/// <summary>
/// Retro-2D stone Display &amp; Audio Settings modal launched from Escape Menu, Title Menu, or <c>F10</c>
/// when Modern UI is active, backed directly by <see cref="AppDisplaySettingsActions"/>.
/// </summary>
[App]
public class ModernDisplayAudioView(
    ArenaRetroStyle style,
    AppDisplaySettingsActions actions,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus,
    ModernOverlayCoordinator overlays)
{
    private const int DisplayRowCount = 5;
    private const int TotalRowCount = 12;

    private NavState nav;

    /// <summary>Updates active input device hint and polls keyboard/controller navigation across all settings.</summary>
    public void Update() => Update(true);

    /// <summary>Updates active input device hint and optionally polls keyboard/controller navigation.</summary>
    public void Update(bool pollInput)
    {
        nav.IsGamepad = menuFocus.IsGamepadActive;

        if (!pollInput)
            return;

        if (modernControls.MenuCancel.WasPressed)
        {
            overlays.Close();
            return;
        }

        if (modernControls.MenuTabPrev.WasPressed || modernControls.MenuTabNext.WasPressed)
        {
            nav.FocusIndex = menuFocus.ShowFocusHighlight && nav.FocusIndex >= DisplayRowCount ? 0 : DisplayRowCount;
            menuFocus.ActivateKeyboardNavigation();
        }

        var step = modernControls.MenuNavigate.DigitalStep;
        var adj = modernControls.MenuAdjust.DigitalStep;

        if (step.Y != 0)
            nav.FocusIndex = menuFocus.StepWrapping(nav.FocusIndex, step.Y, TotalRowCount);

        if (step.X != 0 || adj != 0)
            AdjustFocusedRow(step.X != 0 ? step.X : adj);

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            ActivateFocusedRow();
    }

    /// <summary>Mounts the Retro-2D Display &amp; Audio Settings modal under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var dim)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var panel)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitSize(dim, 1040f, 592f, 32f, 32f))
                .PaddingV((24f, 18f, 24f, 16f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.GranitePanel(panel, addRivets: true);
            {
                BuildHeader(panel);

                Node(panel, out var cols)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(18f);
                {
                    BuildDisplayColumn(cols);
                    BuildAudioRenderColumn(cols);
                }

                BuildFooter(panel);
            }
        }

        return dim;
    }

    private void BuildHeader(EntMut panel)
    {
        Node(panel, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(12f);
        {
            Node(bar)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(24)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextV("DISPLAY & AUDIO SETTINGS");

            Node(bar, out var close)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((148f, 42f))
                .TextF(() => nav.IsGamepad ? "CLOSE (B)" : "CLOSE [Esc]")
                .OnClickF(overlays.Close);
            style.StoneButton(close, 2, () => false, isDanger: false);
            close.Mutate().FontSizeV(16);
        }
    }

    private void BuildDisplayColumn(EntMut cols)
    {
        Node(cols, out var col)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((18f, 14f, 18f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(10f);
        style.MarbleSlab(col);
        {
            AddSectionTitle(col, "DISPLAY");
            BuildChoiceRow(col, 0, "WINDOW",
                new ChoiceOption(() => "Windowed", () => actions.IsWindowed, actions.SetWindowed),
                new ChoiceOption(() => "Maximized", () => actions.IsMaximized, actions.SetMaximized),
                new ChoiceOption(() => "Borderless", () => actions.IsBorderless, actions.SetBorderless));
            BuildSingleBtnRow(col, 1, "MONITOR", () => actions.FormatMonitorLabel().ToString(), actions.CycleMonitor);
            BuildTwoChoiceRow(col, 2, "VSYNC",
                new ChoiceOption(() => "Off", () => actions.VSyncMode == VSyncMode.Off, () => actions.SetVSync(VSyncMode.Off)),
                new ChoiceOption(() => "On", () => actions.VSyncMode == VSyncMode.On, () => actions.SetVSync(VSyncMode.On)));
            BuildChoiceRow(col, 3, "FPS CAP",
                new ChoiceOption(() => "Uncapped", () => actions.MaxFps == 0, () => actions.SetForegroundFps(0)),
                new ChoiceOption(() => "60", () => actions.MaxFps == 60, () => actions.SetForegroundFps(60)),
                new ChoiceOption(() => "120", () => actions.MaxFps == 120, () => actions.SetForegroundFps(120)));
            BuildSingleBtnRow(col, 4, "DEFAULTS", () => "APPLY OPTIMAL DISPLAY DEFAULTS", actions.ApplyDisplayDefaults);
        }
    }

    private void BuildAudioRenderColumn(EntMut cols)
    {
        Node(cols, out var col)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((18f, 14f, 18f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(10f);
        style.MarbleSlab(col);
        {
            AddSectionTitle(col, "RENDERER & AUDIO");
            BuildTwoChoiceRow(col, 5, "3D ENGINE",
                new ChoiceOption(() => nav.IsGamepad ? "Modern" : "Modern [F5]", () => actions.IsModernRenderer,
                    () => actions.SetRenderMode(ArenaRenderMode.Modern)),
                new ChoiceOption(() => nav.IsGamepad ? "Classic" : "Classic [F5]", () => !actions.IsModernRenderer,
                    () => actions.SetRenderMode(ArenaRenderMode.Classic)));
            BuildTwoChoiceRow(col, 6, "UI STYLE",
                new ChoiceOption(() => nav.IsGamepad ? "Modern" : "Modern [F6]", () => actions.IsModernUi,
                    () => actions.SetUiMode(ArenaUiMode.Modern)),
                new ChoiceOption(() => nav.IsGamepad ? "Classic" : "Classic [F6]", () => !actions.IsModernUi,
                    () => actions.SetUiMode(ArenaUiMode.Classic)));
            BuildStepperRow(col, 7, "RENDER SCALE", () => actions.FormatRenderScaleLabel().ToString(),
                () => actions.StepRenderScale(-1), () => actions.StepRenderScale(1));
            BuildStepperRow(col, 8, "DETAIL RINGS", () => actions.FormatDetailLabel().ToString(),
                () => actions.StepDetailRings(-1), () => actions.StepDetailRings(1));
            BuildSingleBtnRow(col, 9, "MUSIC SYNTH",
                () => actions.IsGeneralMidi
                    ? (nav.IsGamepad ? "General MIDI" : "General MIDI [F7]")
                    : (nav.IsGamepad ? "OPL2 FM" : "OPL2 FM [F7]"),
                actions.ToggleMusicBackend);
            BuildStepperRow(col, 10, "SFX VOLUME", () => actions.FormatSfxVolumeLabel().ToString(),
                () => actions.StepSfxVolume(-1), () => actions.StepSfxVolume(1));
            BuildStepperRow(col, 11, "MUSIC VOLUME", () => actions.FormatMusicVolumeLabel().ToString(),
                () => actions.StepMusicVolume(-1), () => actions.StepMusicVolume(1));
        }
    }

    private void AddSectionTitle(EntMut col, string text) =>
        Node(col).SizeRelativeV((1f, 0f)).SizeV((0f, 26f)).FontV(style.Fonts.Heading).FontSizeV(18)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.BrightGold).TextV(text);

    private void BuildSingleBtnRow(EntMut col, int idx, string label, Func<string> value, Action onClick)
    {
        var row = CreateSettingRow(col, idx, 8f);
        AddRowLabel(row, label, idx);
        Node(row, out var btn).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextF(() => value()).OnClickF(() =>
        {
            nav.FocusIndex = idx;
            onClick();
        });
        style.StoneButton(btn, idx, () => nav.FocusIndex == idx, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }

    private void BuildTwoChoiceRow(EntMut col, int idx, string label, ChoiceOption a, ChoiceOption b)
    {
        var row = CreateSettingRow(col, idx, 8f);
        AddRowLabel(row, label, idx);
        AddChoiceTab(row, idx, a, 0);
        AddChoiceTab(row, idx, b, 1);
    }

    private void BuildChoiceRow(EntMut col, int idx, string label, ChoiceOption a, ChoiceOption b, ChoiceOption c)
    {
        var row = CreateSettingRow(col, idx, 6f);
        AddRowLabel(row, label, idx);
        AddChoiceTab(row, idx, a, 0);
        AddChoiceTab(row, idx, b, 1);
        AddChoiceTab(row, idx, c, 2);
    }

    private void BuildStepperRow(EntMut col, int idx, string label, Func<string> value, Action dec, Action inc)
    {
        var row = CreateSettingRow(col, idx, 6f);
        AddRowLabel(row, label, idx);
        AddStepBtn(row, "-", 0, () => { nav.FocusIndex = idx; dec(); });
        Node(row, out var val).SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Mono).FontSizeV(16)
            .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.ArenaGreen).TextF(() => value());
        style.GoldFramedBox(val, () => IsRowFocused(idx));
        AddStepBtn(row, "+", 1, () => { nav.FocusIndex = idx; inc(); });
    }

    private EntMut CreateSettingRow(EntMut col, int idx, float spacing)
    {
        Node(col, out var row).SizeRelativeV((1f, 0f)).SizeV((0f, 40f)).PaddingV((4f, 0f, 4f, 0f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(spacing);
        ArenaRetroStyle.AddReactiveSolidBorder(row, () => IsRowFocused(idx) ? ArenaRetroPalette.FocusGoldLight : Vec4.Zero, 1.5f);
        return row;
    }

    private void AddRowLabel(EntMut row, string label, int idx) =>
        Node(row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((124f, 40f))
            .FontV(style.Fonts.Heading).FontSizeV(14).TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorF(() => IsRowFocused(idx) ? ArenaRetroPalette.FocusText : ArenaRetroPalette.GoldText).TextV(label);

    private bool IsRowFocused(int idx) => style.ShowFocusHighlight && nav.FocusIndex == idx;

    private void AddChoiceTab(EntMut row, int idx, ChoiceOption opt, int stagger)
    {
        Node(row, out var btn).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextF(() => opt.Text()).OnClickF(() =>
        {
            nav.FocusIndex = idx;
            opt.Click();
        });
        style.RetroTab(btn, stagger, opt.Active);
        btn.Mutate().FontSizeV(14);
    }

    private void AddStepBtn(EntMut row, string label, int stagger, Action onClick)
    {
        Node(row, out var btn).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((42f, 40f))
            .TextV(label).OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
    }

    private void BuildFooter(EntMut panel)
    {
        Node(panel, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 34f))
            .PaddingV((12f, 4f, 12f, 4f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        style.GranitePanel(footer, addRivets: false);
        {
            Node(footer, out var kbm).IsDisabledF(() => nav.IsGamepad).SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
            style.AddKeycapPrompt(kbm, "Arrows", "Navigate / Adjust");
            style.AddKeycapPrompt(kbm, "Enter", "Toggle / Apply");
            style.AddKeycapPrompt(kbm, "Esc / F10", "Close");

            Node(footer, out var pad).IsDisabledF(() => !nav.IsGamepad).SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
            style.AddGamepadPrompt(pad, "LS/DPad", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Navigate / Adjust");
            style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Toggle / Apply");
            style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Close");
        }
    }

    private void AdjustFocusedRow(int dir)
    {
        switch (nav.FocusIndex)
        {
            case 0: StepWindowMode(dir); break;
            case 1: actions.CycleMonitor(); break;
            case 2: actions.SetVSync(actions.VSyncMode == VSyncMode.On ? VSyncMode.Off : VSyncMode.On); break;
            case 3: StepFpsCap(dir); break;
            case 5: actions.SetRenderMode(actions.IsModernRenderer ? ArenaRenderMode.Classic : ArenaRenderMode.Modern); break;
            case 6: actions.SetUiMode(actions.IsModernUi ? ArenaUiMode.Classic : ArenaUiMode.Modern); break;
            case 7: actions.StepRenderScale(dir); break;
            case 8: actions.StepDetailRings(dir); break;
            case 9: actions.ToggleMusicBackend(); break;
            case 10: actions.StepSfxVolume(dir); break;
            case 11: actions.StepMusicVolume(dir); break;
        }
    }

    private void ActivateFocusedRow()
    {
        if (nav.FocusIndex == 4)
            actions.ApplyDisplayDefaults();
        else AdjustFocusedRow(1);
    }

    private void StepWindowMode(int dir)
    {
        var cur = actions.IsWindowed ? 0 : (actions.IsMaximized ? 1 : 2);
        var next = (cur + dir + 3) % 3;

        if (next == 0) actions.SetWindowed();
        else if (next == 1) actions.SetMaximized();
        else actions.SetBorderless();
    }

    private void StepFpsCap(int dir)
    {
        var cur = actions.MaxFps == 0 ? 0 : (actions.MaxFps == 60 ? 1 : 2);
        var next = (cur + dir + 3) % 3;
        actions.SetForegroundFps(next == 0 ? 0 : (next == 1 ? 60 : 120));
    }

    private readonly record struct ChoiceOption(Func<string> Text, Func<bool> Active, Action Click);

    private struct NavState
    {
        public int FocusIndex;
        public bool IsGamepad;
    }
}
