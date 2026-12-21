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
    RootUiCursor uiCursor,
    ModernOverlayCoordinator overlays)
{
    private readonly record struct ChoiceOption(string Text, Func<bool> Active, Action Click);

    private bool isGamepad;

    /// <summary>Updates active input device hint and optionally polls close controls.</summary>
    public void Update(bool pollInput = true)
    {
        isGamepad = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        if (pollInput && modernControls.MenuCancel.WasPressed)
            overlays.Close();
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
                .SizeV((1040f, 592f))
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
                .TextV("CLOSE [Esc]")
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
            BuildChoiceRow(col, "WINDOW",
                new ChoiceOption("Windowed", () => actions.IsWindowed, actions.SetWindowed),
                new ChoiceOption("Maximized", () => actions.IsMaximized, actions.SetMaximized),
                new ChoiceOption("Borderless", () => actions.IsBorderless, actions.SetBorderless));
            BuildSingleBtnRow(col, "MONITOR", () => actions.FormatMonitorLabel().ToString(), actions.CycleMonitor);
            BuildTwoChoiceRow(col, "VSYNC",
                new ChoiceOption("Off", () => actions.VSyncMode == VSyncMode.Off, () => actions.SetVSync(VSyncMode.Off)),
                new ChoiceOption("On", () => actions.VSyncMode == VSyncMode.On, () => actions.SetVSync(VSyncMode.On)));
            BuildChoiceRow(col, "FPS CAP",
                new ChoiceOption("Uncapped", () => actions.MaxFps == 0, () => actions.SetForegroundFps(0)),
                new ChoiceOption("60", () => actions.MaxFps == 60, () => actions.SetForegroundFps(60)),
                new ChoiceOption("120", () => actions.MaxFps == 120, () => actions.SetForegroundFps(120)));
            BuildSingleBtnRow(col, "DEFAULTS", () => "APPLY OPTIMAL DISPLAY DEFAULTS", actions.ApplyDisplayDefaults);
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
            BuildTwoChoiceRow(col, "3D ENGINE",
                new ChoiceOption("Modern [F5]", () => actions.IsModernRenderer, () => actions.SetRenderMode(ArenaRenderMode.Modern)),
                new ChoiceOption("Classic [F5]", () => !actions.IsModernRenderer, () => actions.SetRenderMode(ArenaRenderMode.Classic)));
            BuildTwoChoiceRow(col, "UI STYLE",
                new ChoiceOption("Modern [F6]", () => actions.IsModernUi, () => actions.SetUiMode(ArenaUiMode.Modern)),
                new ChoiceOption("Classic [F6]", () => !actions.IsModernUi, () => actions.SetUiMode(ArenaUiMode.Classic)));
            BuildStepperRow(col, "RENDER SCALE", () => actions.FormatRenderScaleLabel().ToString(),
                () => actions.StepRenderScale(-1), () => actions.StepRenderScale(1));
            BuildStepperRow(col, "DETAIL RINGS", () => actions.FormatDetailLabel().ToString(),
                () => actions.StepDetailRings(-1), () => actions.StepDetailRings(1));
            BuildSingleBtnRow(col, "MUSIC SYNTH",
                () => actions.IsGeneralMidi ? "General MIDI [F7]" : "OPL2 FM [F7]", actions.ToggleMusicBackend);
            BuildStepperRow(col, "SFX VOLUME", () => actions.FormatSfxVolumeLabel().ToString(),
                () => actions.StepSfxVolume(-1), () => actions.StepSfxVolume(1));
            BuildStepperRow(col, "MUSIC VOLUME", () => actions.FormatMusicVolumeLabel().ToString(),
                () => actions.StepMusicVolume(-1), () => actions.StepMusicVolume(1));
        }
    }

    private void AddSectionTitle(EntMut col, string text) =>
        Node(col).SizeRelativeV((1f, 0f)).SizeV((0f, 26f)).FontV(style.Fonts.Heading).FontSizeV(18)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.BrightGold).TextV(text);

    private void BuildSingleBtnRow(EntMut col, string label, Func<string> value, Action onClick)
    {
        Node(col, out var row).SizeRelativeV((1f, 0f)).SizeV((0f, 40f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(8f);
        AddRowLabel(row, label);
        Node(row, out var btn).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextF(() => value()).OnClickF(onClick);
        style.StoneButton(btn, 0, () => false, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }

    private void BuildTwoChoiceRow(EntMut col, string label, ChoiceOption a, ChoiceOption b)
    {
        Node(col, out var row).SizeRelativeV((1f, 0f)).SizeV((0f, 40f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(8f);
        AddRowLabel(row, label);
        AddChoiceTab(row, a.Text, a.Active, a.Click, 0);
        AddChoiceTab(row, b.Text, b.Active, b.Click, 1);
    }

    private void BuildChoiceRow(EntMut col, string label, ChoiceOption a, ChoiceOption b, ChoiceOption c)
    {
        Node(col, out var row).SizeRelativeV((1f, 0f)).SizeV((0f, 40f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(6f);
        AddRowLabel(row, label);
        AddChoiceTab(row, a.Text, a.Active, a.Click, 0);
        AddChoiceTab(row, b.Text, b.Active, b.Click, 1);
        AddChoiceTab(row, c.Text, c.Active, c.Click, 2);
    }

    private void BuildStepperRow(EntMut col, string label, Func<string> value, Action dec, Action inc)
    {
        Node(col, out var row).SizeRelativeV((1f, 0f)).SizeV((0f, 40f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(6f);
        AddRowLabel(row, label);
        AddStepBtn(row, "-", 0, dec);
        Node(row, out var val).SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Mono).FontSizeV(16)
            .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.ArenaGreen).TextF(() => value());
        style.GoldFramedBox(val, () => false);
        AddStepBtn(row, "+", 1, inc);
    }

    private void AddRowLabel(EntMut row, string label) =>
        Node(row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((126f, 40f))
            .FontV(style.Fonts.Heading).FontSizeV(14).TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.GoldText).TextV(label);

    private void AddChoiceTab(EntMut row, string text, Func<bool> active, Action onClick, int stagger)
    {
        Node(row, out var btn).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextV(text).OnClickF(onClick);
        style.RetroTab(btn, stagger, active);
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
            Node(footer, out var kbm).IsDisabledF(() => isGamepad).SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
            style.AddKeycapPrompt(kbm, "F5 / F6 / F7", "Renderer / UI / Music");
            style.AddKeycapPrompt(kbm, "Esc / F10", "Close Settings");

            Node(footer, out var pad).IsDisabledF(() => !isGamepad).SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
            style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Close Settings");
        }
    }
}
