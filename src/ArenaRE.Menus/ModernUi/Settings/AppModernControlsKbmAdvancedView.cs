namespace ArenaRE;

/// <summary>Builds the Layer 2 <c>ADVANCED KEYBOARD &amp; MOUSE</c> tuning panel and shared timing steppers.</summary>
[App]
public class AppModernControlsKbmAdvancedView(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsData data)
{
    /// <summary>Mounts the Layer 2 Advanced Keyboard &amp; Mouse screen under <paramref name="parent"/>.</summary>
    public void Build(EntMut parent)
    {
        Node(parent, out var root)
            .IsDisabledF(() => data.IsControllerScreen || !data.IsSettingsTab || !data.IsAdvancedSettingsOpen)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(16f);
        {
            BuildLeftColumn(root);
            BuildRightColumn(root);
        }
    }

    /// <summary>Mounts Repeat Delay, Repeat Speed, and Sequence Timeout sliders into <paramref name="col"/>.</summary>
    public void AddTimingSteppers(EntMut col, float labelWidth)
    {
        widgets.AddSliderRow(col, "REPEAT DELAY", labelWidth,
            () => (data.Menu.Actions.Settings.Timing.RepeatDelay - 0.05f) / 1.45f,
            f => StepTiming(t => t with { RepeatDelay = Math.Clamp(MathF.Round((0.05f + f * 1.45f) * 50f) / 50f, 0.05f, 1.5f) }),
            () => $"{data.Menu.Actions.Settings.Timing.RepeatDelay:0.00} s",
            () => StepTiming(t => t with { RepeatDelay = Math.Clamp(MathF.Round((t.RepeatDelay - 0.02f) * 50f) / 50f, 0.05f, 1.5f) }),
            () => StepTiming(t => t with { RepeatDelay = Math.Clamp(MathF.Round((t.RepeatDelay + 0.02f) * 50f) / 50f, 0.05f, 1.5f) }),
            "Initial hold time before menu repeat begins.");
        widgets.AddSliderRow(col, "REPEAT SPEED", labelWidth,
            () => (data.Menu.Actions.Settings.Timing.RepeatInterval - 0.02f) / 0.48f,
            f => StepTiming(t => t with { RepeatInterval = Math.Clamp(MathF.Round((0.02f + f * 0.48f) * 100f) / 100f, 0.02f, 0.5f) }),
            () => $"{data.Menu.Actions.Settings.Timing.RepeatInterval:0.00} s",
            () => StepRepeatInterval(-0.01f),
            () => StepRepeatInterval(0.01f),
            "Interval between repeated menu steps while held.");
        widgets.AddSliderRow(col, "SEQ. TIMEOUT", labelWidth,
            () => (data.Menu.Actions.Settings.Timing.SequenceTimeout - 0.25f) / 4.75f,
            f => StepTiming(t => t with { SequenceTimeout = Math.Clamp(MathF.Round((0.25f + f * 4.75f) * 10f) / 10f, 0.25f, 5f) }),
            () => $"{data.Menu.Actions.Settings.Timing.SequenceTimeout:0.00} s",
            () => StepTiming(t => t with { SequenceTimeout = Math.Clamp(MathF.Round((t.SequenceTimeout - 0.1f) * 10f) / 10f, 0.25f, 5f) }),
            () => StepTiming(t => t with { SequenceTimeout = Math.Clamp(MathF.Round((t.SequenceTimeout + 0.1f) * 10f) / 10f, 0.25f, 5f) }),
            "Maximum pause allowed between steps of a multi-key sequence.");
    }

    private void BuildLeftColumn(EntMut root)
    {
        Node(root, out var left)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((20f, 16f, 20f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(12f);
        style.MarbleSlab(left);
        {
            Node(left).SizeRelativeV((1f, 0f)).SizeV((0f, 24f)).FontV(style.Fonts.Heading).FontSizeV(16)
                .TextColorV(ArenaRetroPalette.BrightGold).TextV("SPLIT SENSITIVITY & LAYOUT");

            widgets.AddSliderRow(left, "MOUSE SENS X", 148f,
                () => (data.Menu.Actions.Settings.Mouse.Sensitivity.X - 0.1f) / 4.9f,
                f => SetMouseAxisFraction(true, f),
                () => $"{data.Menu.Actions.Settings.Mouse.Sensitivity.X:0.00}x",
                () => StepMouseAxis(true, -0.05f), () => StepMouseAxis(true, 0.05f),
                "Horizontal mouse sensitivity multiplier.");
            widgets.AddSliderRow(left, "MOUSE SENS Y", 148f,
                () => (data.Menu.Actions.Settings.Mouse.Sensitivity.Y - 0.1f) / 4.9f,
                f => SetMouseAxisFraction(false, f),
                () => $"{data.Menu.Actions.Settings.Mouse.Sensitivity.Y:0.00}x",
                () => StepMouseAxis(false, -0.05f), () => StepMouseAxis(false, 0.05f),
                "Vertical mouse sensitivity multiplier.");

            Node(left).SizeRelativeV((1f, 0f)).SizeV((0f, 22f)).FontV(style.Fonts.Heading).FontSizeV(14)
                .TextColorV(ArenaRetroPalette.GoldText).TextV("KEYBOARD LAYOUT");
            Node(left, out var layoutBox)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 40f))
                .FontV(style.Fonts.Mono)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ArenaGreen)
                .TextF(() => data.Menu.DetectedKeyboardLayoutLabel)
                .TooltipV("Detected OS keyboard layout used for physical Key.* prompt labels.");
            style.GoldFramedBox(layoutBox, () => false);

            Node(left).SizeRelativeV((1f, 0f)).SizeWeightV(1f);

            Node(left, out var reset)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 36f))
                .TextV("RESET ADVANCED DEFAULTS")
                .OnClickF(() => data.Modals.RequestReset(AppModernControlsResetKind.KbmAdvanced));
            style.StoneButton(reset, 4, () => false, true);
            reset.Mutate().FontSizeV(14);
        }
    }

    private void BuildRightColumn(EntMut root)
    {
        Node(root, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((20f, 16f, 20f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(12f);
        style.MarbleSlab(right);
        {
            Node(right).SizeRelativeV((1f, 0f)).SizeV((0f, 24f)).FontV(style.Fonts.Heading).FontSizeV(16)
                .TextColorV(ArenaRetroPalette.BrightGold).TextV("KEY TIMING & SEQUENCES");
            AddTimingSteppers(right, 148f);
        }
    }

    private void SetMouseAxisFraction(bool isX, float frac) =>
        data.UpdateSettings(s =>
        {
            var val = Math.Clamp(MathF.Round((0.1f + frac * 4.9f) * 20f) / 20f, 0.1f, 5f);
            var cur = s.Mouse.Sensitivity;
            return s with { Mouse = s.Mouse with { Sensitivity = isX ? new(val, cur.Y) : new(cur.X, val) } };
        });

    private void StepMouseAxis(bool isX, float delta) =>
        data.UpdateSettings(s =>
        {
            var cur = s.Mouse.Sensitivity;
            var next = isX
                ? new Vec2(Math.Clamp(MathF.Round((cur.X + delta) * 20f) / 20f, 0.1f, 5f), cur.Y)
                : new Vec2(cur.X, Math.Clamp(MathF.Round((cur.Y + delta) * 20f) / 20f, 0.1f, 5f));
            return s with { Mouse = s.Mouse with { Sensitivity = next } };
        });

    private void StepTiming(Func<InputTimingSettings, InputTimingSettings> mutator) =>
        data.UpdateSettings(s => s with { Timing = mutator(s.Timing) });

    private void StepRepeatInterval(float delta) =>
        StepTiming(t => t with { RepeatInterval = Math.Clamp(MathF.Round((t.RepeatInterval + delta) * 100f) / 100f, 0.02f, 0.5f) });
}
