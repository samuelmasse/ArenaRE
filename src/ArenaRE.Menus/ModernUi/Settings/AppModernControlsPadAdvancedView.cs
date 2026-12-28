namespace ArenaRE;

/// <summary>Builds the Layer 2 <c>ADVANCED CONTROLLER TUNING</c> screen (split axes, triggers, deadzones, and look curve).</summary>
[App]
public class AppModernControlsPadAdvancedView(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsVisualizers visualizers,
    AppModernControlsKbmAdvancedView kbmAdvanced,
    AppModernControlsData data)
{
    /// <summary>Mounts the Layer 2 Advanced Controller Tuning screen under <paramref name="parent"/>.</summary>
    public void Build(EntMut parent)
    {
        Node(parent, out var root)
            .IsDisabledF(() => !data.IsControllerScreen || !data.IsSettingsTab || !data.IsAdvancedSettingsOpen)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(14f);
        {
            BuildLeftColumn(root);
            BuildRightColumn(root);
        }
    }

    private void BuildLeftColumn(EntMut root)
    {
        Node(root, out var left)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(0.95f)
            .PaddingV((16f, 12f, 16f, 12f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(7f);
        style.MarbleSlab(left);
        {
            AddHeading(left, "SPLIT AXES & TRIGGERS");
            widgets.AddSliderRow(left, "LOOK SENS X", 132f,
                () => (data.Menu.Actions.Settings.Gamepad.Sensitivity.X - 0.1f) / 4.9f,
                f => SetPadAxisFraction(true, f),
                () => $"{data.Menu.Actions.Settings.Gamepad.Sensitivity.X:0.00}x",
                () => StepPadAxis(true, -0.05f), () => StepPadAxis(true, 0.05f),
                "Horizontal look stick sensitivity.");
            widgets.AddSliderRow(left, "LOOK SENS Y", 132f,
                () => (data.Menu.Actions.Settings.Gamepad.Sensitivity.Y - 0.1f) / 4.9f,
                f => SetPadAxisFraction(false, f),
                () => $"{data.Menu.Actions.Settings.Gamepad.Sensitivity.Y:0.00}x",
                () => StepPadAxis(false, -0.05f), () => StepPadAxis(false, 0.05f),
                "Vertical look stick sensitivity.");

            AddSubHeading(left, "TRIGGER THRESHOLDS (LT / RT)");
            visualizers.AddTriggerHysteresisBar(left, () => data.Menu.Actions.Settings.Gamepad.TriggerThreshold);
            widgets.AddSliderRow(left, "PRESS POINT", 132f,
                () => (data.Menu.Actions.Settings.Gamepad.TriggerThreshold.X - 0.05f) / 0.90f,
                f => SetTriggerFraction(true, f),
                () => $"{(int)MathF.Round(data.Menu.Actions.Settings.Gamepad.TriggerThreshold.X * 100f)}%",
                () => StepTrigger(true, -0.05f), () => StepTrigger(true, 0.05f),
                "Trigger pull depth required to activate a digital action.");
            widgets.AddSliderRow(left, "RELEASE PT", 132f,
                () => (data.Menu.Actions.Settings.Gamepad.TriggerThreshold.Y - 0.01f) / 0.94f,
                f => SetTriggerFraction(false, f),
                () => $"{(int)MathF.Round(data.Menu.Actions.Settings.Gamepad.TriggerThreshold.Y * 100f)}%",
                () => StepTrigger(false, -0.05f), () => StepTrigger(false, 0.05f),
                "Trigger release depth below which the digital action turns off.");

            kbmAdvanced.AddTimingSteppers(left, 132f);

            Node(left, out var reset)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 34f))
                .TextV("RESET ADVANCED DEFAULTS")
                .OnClickF(() => data.Modals.RequestReset(AppModernControlsResetKind.ControllerAdvanced));
            style.StoneButton(reset, 4, () => false, true);
            reset.Mutate().FontSizeV(13);
        }
    }

    private void BuildRightColumn(EntMut root)
    {
        Node(root, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1.05f)
            .PaddingV((16f, 12f, 16f, 12f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        style.MarbleSlab(right);
        {
            BuildDeadzoneHeader(right);

            Node(right, out var sticks)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 164f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                BuildStickCard(sticks, "LEFT STICK", true);
                BuildStickCard(sticks, "RIGHT STICK", false);
            }

            BuildCurveCard(right);
        }
    }

    private void BuildDeadzoneHeader(EntMut right)
    {
        Node(right, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 30f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        {
            Node(bar)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextV("DEADZONES & RESPONSE CURVE");

            AddDzModeTab(bar, "RADIAL", InputDeadzoneMode.Radial, 0);
            AddDzModeTab(bar, "AXIAL", InputDeadzoneMode.Axial, 1);
        }
    }

    private void AddDzModeTab(EntMut bar, string label, InputDeadzoneMode mode, int stagger)
    {
        Node(bar, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((76f, 28f))
            .TextV(label)
            .TooltipV("Radial measures circular stick tilt; Axial filters X and Y independently.")
            .OnClickF(() => data.UpdateSettings(s => s with { Gamepad = s.Gamepad with { DeadzoneMode = mode } }));
        style.RetroTab(btn, stagger, () => data.Menu.Actions.Settings.Gamepad.DeadzoneMode == mode);
        btn.Mutate().FontSizeV(12);
    }

    private void BuildStickCard(EntMut parent, string title, bool isLeft)
    {
        Node(parent, out var card)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((10f, 8f, 10f, 8f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(6f);
        style.GoldFramedBox(card, () => false);
        {
            AddSubHeading(card, title);
            Node(card, out var body)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                visualizers.AddStickDeadzoneVisualizer(
                    body,
                    () => ReadStickDeadzone(isLeft),
                    () => data.Menu.Actions.Settings.Gamepad.DeadzoneMode);

                Node(body, out var ctrls)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(4f);
                {
                    widgets.AddCompactSlider(ctrls, "INNER",
                        () => ReadStickDeadzone(isLeft).X / 0.6f,
                        f => SetDeadzoneFraction(isLeft, true, f),
                        () => $"{(int)MathF.Round(ReadStickDeadzone(isLeft).X * 100f)}%",
                        () => StepDeadzone(isLeft, true, -0.02f), () => StepDeadzone(isLeft, true, 0.02f));
                    widgets.AddCompactSlider(ctrls, "OUTER",
                        () => (ReadStickDeadzone(isLeft).Y - 0.05f) / 0.95f,
                        f => SetDeadzoneFraction(isLeft, false, f),
                        () => $"{(int)MathF.Round(ReadStickDeadzone(isLeft).Y * 100f)}%",
                        () => StepDeadzone(isLeft, false, -0.02f), () => StepDeadzone(isLeft, false, 0.02f));
                }
            }
        }
    }

    private void BuildCurveCard(EntMut right)
    {
        Node(right, out var card)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((12f, 10f, 12f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(8f);
        style.GoldFramedBox(card, () => false);
        {
            AddSubHeading(card, "LOOK RESPONSE CURVE");
            Node(card, out var body)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(12f);
            {
                visualizers.AddLookCurveGraph(body, () => data.Menu.Actions.Settings.Timing.GamepadLookCurve);
                Node(body, out var ctrls)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(8f);
                {
                    widgets.AddCompactSlider(ctrls, "CURVE EXPONENT",
                        () => (data.Menu.Actions.Settings.Timing.GamepadLookCurve - 0.5f) / 3.5f,
                        SetCurveFraction,
                        () => $"{data.Menu.Actions.Settings.Timing.GamepadLookCurve:0.00}",
                        () => StepCurve(-0.1f), () => StepCurve(0.1f));
                    widgets.AddCompactSlider(ctrls, "MAX TURN SPEED",
                        () => (data.Menu.Actions.Settings.Timing.GamepadLookSpeed - 60f) / 1140f,
                        SetSpeedFraction,
                        () => $"{(int)MathF.Round(data.Menu.Actions.Settings.Timing.GamepadLookSpeed)} deg/s",
                        () => StepSpeed(-20f), () => StepSpeed(20f));
                }
            }
        }
    }

    private void AddHeading(EntMut col, string text) =>
        Node(col).SizeRelativeV((1f, 0f)).SizeV((0f, 22f)).FontV(style.Fonts.Heading).FontSizeV(16)
            .TextColorV(ArenaRetroPalette.BrightGold).TextV(text);

    private void AddSubHeading(EntMut col, string text) =>
        Node(col).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 18f))
            .FontV(style.Fonts.Heading).FontSizeV(13).TextColorV(ArenaRetroPalette.GoldText).TextV(text);

    private void SetPadAxisFraction(bool isX, float frac) =>
        data.UpdateSettings(s =>
        {
            var val = Math.Clamp(MathF.Round((0.1f + frac * 4.9f) * 20f) / 20f, 0.1f, 5f);
            var cur = s.Gamepad.Sensitivity;
            return s with { Gamepad = s.Gamepad with { Sensitivity = isX ? new(val, cur.Y) : new(cur.X, val) } };
        });

    private void StepPadAxis(bool isX, float delta) =>
        data.UpdateSettings(s =>
        {
            var cur = s.Gamepad.Sensitivity;
            var next = isX
                ? new Vec2(Math.Clamp(MathF.Round((cur.X + delta) * 20f) / 20f, 0.1f, 5f), cur.Y)
                : new Vec2(cur.X, Math.Clamp(MathF.Round((cur.Y + delta) * 20f) / 20f, 0.1f, 5f));
            return s with { Gamepad = s.Gamepad with { Sensitivity = next } };
        });

    private void SetTriggerFraction(bool isPress, float frac) =>
        data.UpdateSettings(s =>
        {
            var cur = s.Gamepad.TriggerThreshold;
            var press = isPress ? Math.Clamp(MathF.Round((0.05f + frac * 0.90f) * 20f) / 20f, 0.05f, 0.95f) : cur.X;
            var rel = isPress ? MathF.Min(cur.Y, MathF.Max(0.01f, press - 0.05f))
                : Math.Clamp(MathF.Round((0.01f + frac * 0.94f) * 20f) / 20f, 0.01f, press);
            return s with { Gamepad = s.Gamepad with { TriggerThreshold = (press, rel) } };
        });

    private void StepTrigger(bool isPress, float delta) =>
        data.UpdateSettings(s =>
        {
            var cur = s.Gamepad.TriggerThreshold;
            var press = isPress ? Math.Clamp(MathF.Round((cur.X + delta) * 20f) / 20f, 0.05f, 0.95f) : cur.X;
            var rel = isPress ? MathF.Min(cur.Y, MathF.Max(0.01f, press - 0.05f))
                : Math.Clamp(MathF.Round((cur.Y + delta) * 20f) / 20f, 0.01f, press);
            return s with { Gamepad = s.Gamepad with { TriggerThreshold = (press, rel) } };
        });

    private void SetDeadzoneFraction(bool isLeft, bool isInner, float frac) =>
        data.UpdateSettings(s =>
        {
            var cur = isLeft ? s.Gamepad.LeftStickDeadzone : s.Gamepad.RightStickDeadzone;
            var inner = isInner ? Math.Clamp(MathF.Round(frac * 0.6f * 50f) / 50f, 0f, 0.6f) : cur.X;
            var outer = isInner ? MathF.Max(cur.Y, inner + 0.05f)
                : Math.Clamp(MathF.Round((0.05f + frac * 0.95f) * 50f) / 50f, inner + 0.05f, 1f);
            var pad = isLeft
                ? s.Gamepad with { LeftStickDeadzone = (inner, outer) }
                : s.Gamepad with { RightStickDeadzone = (inner, outer) };
            return s with { Gamepad = pad };
        });

    private void StepDeadzone(bool isLeft, bool isInner, float delta) =>
        data.UpdateSettings(s =>
        {
            var cur = isLeft ? s.Gamepad.LeftStickDeadzone : s.Gamepad.RightStickDeadzone;
            var inner = isInner ? Math.Clamp(MathF.Round((cur.X + delta) * 50f) / 50f, 0f, 0.6f) : cur.X;
            var outer = isInner ? MathF.Max(cur.Y, inner + 0.05f) : Math.Clamp(MathF.Round((cur.Y + delta) * 50f) / 50f, inner + 0.05f, 1f);
            var pad = isLeft
                ? s.Gamepad with { LeftStickDeadzone = (inner, outer) }
                : s.Gamepad with { RightStickDeadzone = (inner, outer) };
            return s with { Gamepad = pad };
        });

    private Vec2 ReadStickDeadzone(bool isLeft) =>
        isLeft ? data.Menu.Actions.Settings.Gamepad.LeftStickDeadzone : data.Menu.Actions.Settings.Gamepad.RightStickDeadzone;

    private void SetCurveFraction(float frac) =>
        data.UpdateSettings(s => s with
        {
            Timing = s.Timing with { GamepadLookCurve = Math.Clamp(MathF.Round((0.5f + frac * 3.5f) * 10f) / 10f, 0.5f, 4f) }
        });

    private void StepCurve(float delta) =>
        data.UpdateSettings(s => s with
        {
            Timing = s.Timing with { GamepadLookCurve = Math.Clamp(MathF.Round((s.Timing.GamepadLookCurve + delta) * 10f) / 10f, 0.5f, 4f) }
        });

    private void SetSpeedFraction(float frac) =>
        data.UpdateSettings(s => s with
        {
            Timing = s.Timing with { GamepadLookSpeed = Math.Clamp(MathF.Round((60f + frac * 1140f) / 20f) * 20f, 60f, 1200f) }
        });

    private void StepSpeed(float delta) =>
        data.UpdateSettings(s => s with
        {
            Timing = s.Timing with { GamepadLookSpeed = Math.Clamp(s.Timing.GamepadLookSpeed + delta, 60f, 1200f) }
        });
}
