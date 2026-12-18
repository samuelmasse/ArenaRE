namespace ArenaRE;

/// <summary>Blend UI modal exposing AlvorKit window mode, monitor, VSync, FPS caps, and ArenaRE audio/detail controls.</summary>
[App]
public class AppDisplaySettingsMenu(
    RootBlendUi bl,
    AppStyle s,
    AppControls controls,
    AppDisplaySettingsActions actions,
    AppDisplayAudioSettingsMenu audioMenu)
{
    /// <summary>Mounts the Display &amp; Rendering Settings modal under <paramref name="root"/> and returns its root container.</summary>
    public EntMut Create(EntMut root, Action onClose)
    {
        Node(root, out var layer)
            .Mutate(bl.S.ModalLayer);
        {
            Node(layer, out var card)
                .Mutate(bl.S.ModalPanel)
                .InnerSizingV(InnerSizing.None)
                .SizeV((640f, 0f))
                .SizeInnerSumRelativeV((0f, 1f));
            {
                Node(card)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 2f))
                    .ColorV(s.AccentColor);

                Node(card, out var titleBar)
                    .Mutate(bl.S.HeaderStrip)
                    .SizeV((0f, 36f))
                    .PaddingV((16f, 0f, 16f, 0f));
                {
                    Node(titleBar)
                        .Mutate(bl.S.EmphasisText)
                        .SizeWeightV(1f)
                        .SizeRelativeV((1f, 1f))
                        .FontSizeV(14)
                        .TextV("ArenaRE — Display & Rendering Settings");

                    Node(titleBar)
                        .Mutate(bl.S.MutedLabel)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .AlignmentV(Alignment.Vertical)
                        .TextF(() => controls.FormatPrompt(controls.ToggleDisplaySettings.Id, "F10"));
                }

                Node(card, out var body)
                    .SizeRelativeV((1f, 0f))
                    .SizeInnerSumRelativeV((0f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .PaddingV((18f, 16f, 18f, 16f))
                    .InnerSpacingV(12f);
                {
                    Node(body)
                        .Mutate(bl.S.MutedLabel)
                        .TextV("WINDOW & DISPLAY");

                    Node(body, out var modeRow)
                        .Mutate(s.SettingRow);
                    {
                        Node(modeRow)
                            .Mutate(s.SettingLabel)
                            .TextV("Window Mode")
                            .TooltipV("Window Mode (F11)\nSwitch between resizable windowed, maximized, and borderless fullscreen.");

                        Node(modeRow)
                            .Mutate(n => s.TogglePill(n, () => actions.IsWindowed))
                            .TextV("Windowed")
                            .OnClickF(actions.SetWindowed)
                            .TooltipV("Windowed\nResizable desktop window with native title bar.");

                        Node(modeRow)
                            .Mutate(n => s.TogglePill(n, () => actions.IsMaximized))
                            .TextV("Maximized")
                            .OnClickF(actions.SetMaximized)
                            .TooltipV("Maximized\nFills the monitor work area while keeping window chrome.");

                        Node(modeRow)
                            .Mutate(n => s.TogglePill(n, () => actions.IsBorderless))
                            .TextV("Borderless")
                            .OnClickF(actions.SetBorderless)
                            .TooltipV("Borderless Fullscreen\nFull-screen direct scanout with fast Alt-Tab and low latency.");
                    }

                    Node(body, out var monitorRow)
                        .Mutate(s.SettingRow);
                    {
                        Node(monitorRow)
                            .Mutate(s.SettingLabel)
                            .TextV("Monitor")
                            .TooltipV("Active Display\nClick to move the window across connected monitors.");

                        Node(monitorRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextF(actions.FormatMonitorLabel)
                            .OnClickF(actions.CycleMonitor)
                            .TooltipV("Cycle Monitor\nMoves the window to the next connected display.");
                    }

                    Node(body, out var vsyncRow)
                        .Mutate(s.SettingRow);
                    {
                        Node(vsyncRow)
                            .Mutate(s.SettingLabel)
                            .TextV("VSync")
                            .TooltipV("Presentation Sync (F12)\nChoose Off (immediate, lowest latency) or On (FIFO vblank lock).");

                        Node(vsyncRow)
                            .Mutate(n => s.TogglePill(n, () => actions.VSyncMode == VSyncMode.Off))
                            .TextV("Off")
                            .OnClickF(() => actions.SetVSync(VSyncMode.Off))
                            .TooltipV("VSync Off (Immediate)\nLowest latency and uncapped output; pairs well with VRR.");

                        Node(vsyncRow)
                            .Mutate(n => s.TogglePill(n, () => actions.VSyncMode == VSyncMode.On))
                            .TextV("On")
                            .OnClickF(() => actions.SetVSync(VSyncMode.On))
                            .TooltipV("VSync On (FIFO)\nTear-free 1:1 display refresh synchronization.");

                        Node(vsyncRow)
                            .SizeWeightV(1f)
                            .SizeRelativeV((1f, 0f));

                        Node(vsyncRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("Defaults")
                            .OnClickF(actions.ApplyDisplayDefaults)
                            .TooltipV("Reset Display Defaults\nRestores VSync Off, uncapped foreground, and 30 FPS background.");
                    }

                    Node(body, out var fpsRow)
                        .Mutate(s.SettingRow);
                    {
                        Node(fpsRow)
                            .Mutate(s.SettingLabel)
                            .TextV("Max FPS")
                            .TooltipV("Foreground FPS Cap\nFrame-rate cap while focused (0 = Uncapped, min 30).");

                        Node(fpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingForeground && actions.MaxFps == 0))
                            .TextV("Off")
                            .OnClickF(() => actions.SetForegroundFps(0));

                        Node(fpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingForeground && actions.MaxFps == 60))
                            .TextV("60")
                            .OnClickF(() => actions.SetForegroundFps(60));

                        Node(fpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingForeground && actions.MaxFps == 120))
                            .TextV("120")
                            .OnClickF(() => actions.SetForegroundFps(120));

                        Node(fpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingForeground && actions.MaxFps == 144))
                            .TextV("144")
                            .OnClickF(() => actions.SetForegroundFps(144));

                        Node(fpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingForeground && actions.MaxFps == 240))
                            .TextV("240")
                            .OnClickF(() => actions.SetForegroundFps(240));

                        Node(fpsRow)
                            .Mutate(n => s.TogglePill(
                                n, () => !actions.IsEditingForeground && actions.MaxFps == actions.ResolveAdaptiveFpsPreset()))
                            .TextF(actions.FormatAdaptiveFpsLabel)
                            .OnClickF(() => actions.SetForegroundFps(actions.ResolveAdaptiveFpsPreset()))
                            .TooltipV("Adaptive VRR Preset\nMonitor refresh minus 3 FPS (or 360) for VRR displays.");

                        Node(fpsRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("-")
                            .OnClickF(() => actions.StepFpsCap(true, -1))
                            .TooltipV("Step down by 1 FPS (Shift: 10 FPS).");

                        Node(fpsRow)
                            .Mutate(n => s.NumericValueField(n, 74f, () => actions.IsEditingForeground))
                            .TextF(() => actions.FormatFpsValue(true))
                            .OnClickF(() => actions.BeginEdit(true))
                            .TooltipV("Exact Foreground FPS\nClick and type an exact limit (0 = Uncapped, min 30). Enter applies.");

                        Node(fpsRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("+")
                            .OnClickF(() => actions.StepFpsCap(true, 1))
                            .TooltipV("Step up by 1 FPS (Shift: 10 FPS).");
                    }

                    Node(body, out var bgFpsRow)
                        .Mutate(s.SettingRow);
                    {
                        Node(bgFpsRow)
                            .Mutate(s.SettingLabel)
                            .TextV("Background FPS")
                            .TooltipV("Unfocused FPS Cap\nFrame-rate limit while unfocused (0 = Match, min 15).");

                        Node(bgFpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingBackground && actions.BackgroundMaxFps == 0))
                            .TextV("Match")
                            .OnClickF(() => actions.SetBackgroundFps(0));

                        Node(bgFpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingBackground && actions.BackgroundMaxFps == 15))
                            .TextV("15")
                            .OnClickF(() => actions.SetBackgroundFps(15));

                        Node(bgFpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingBackground && actions.BackgroundMaxFps == 30))
                            .TextV("30")
                            .OnClickF(() => actions.SetBackgroundFps(30));

                        Node(bgFpsRow)
                            .Mutate(n => s.TogglePill(n, () => !actions.IsEditingBackground && actions.BackgroundMaxFps == 60))
                            .TextV("60")
                            .OnClickF(() => actions.SetBackgroundFps(60));

                        Node(bgFpsRow)
                            .SizeWeightV(1f)
                            .SizeRelativeV((1f, 0f));

                        Node(bgFpsRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("-")
                            .OnClickF(() => actions.StepFpsCap(false, -1))
                            .TooltipV("Step down by 1 FPS (Shift: 10 FPS).");

                        Node(bgFpsRow)
                            .Mutate(n => s.NumericValueField(n, 74f, () => actions.IsEditingBackground))
                            .TextF(() => actions.FormatFpsValue(false))
                            .OnClickF(() => actions.BeginEdit(false))
                            .TooltipV("Exact Background FPS\nClick and type an exact limit (0 = Match, min 15). Enter applies.");

                        Node(bgFpsRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("+")
                            .OnClickF(() => actions.StepFpsCap(false, 1))
                            .TooltipV("Step up by 1 FPS (Shift: 10 FPS).");
                    }

                    Node(body)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, bl.S.Metrics.Hairline))
                        .ColorV(bl.S.Palette.Border);

                    audioMenu.Create(body);

                    Node(body)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, bl.S.Metrics.Hairline))
                        .ColorV(bl.S.Palette.Border);

                    Node(body, out var footerRow)
                        .Mutate(s.SettingRow);
                    {
                        Node(footerRow)
                            .Mutate(bl.S.MutedText)
                            .SizeWeightV(1f)
                            .SizeRelativeV((1f, 1f))
                            .TextF(() => controls.FormatOverlayFooter());

                        Node(footerRow)
                            .Mutate(bl.S.ActiveButton)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("Close")
                            .OnClickF(onClose);
                    }
                }
            }
        }

        return layer;
    }
}
