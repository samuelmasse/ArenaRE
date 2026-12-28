namespace ArenaRE;

/// <summary>Builds the Layer 1 basic <c>SETTINGS</c> tab for Keyboard &amp; Mouse and Controller screens.</summary>
[App]
public class AppModernControlsSettingsView(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsData data)
{
    private const float LabelWidth = 178f;

    /// <summary>Mounts the basic KBM and Controller Settings panels under <paramref name="parent"/>.</summary>
    public void Build(EntMut parent)
    {
        BuildKbmSettings(parent);
        BuildPadSettings(parent);
    }

    private void BuildKbmSettings(EntMut parent)
    {
        Node(parent, out var wrap)
            .IsDisabledF(() => data.IsControllerScreen || !data.IsSettingsTab || data.IsAdvancedSettingsOpen)
            .SizeRelativeV((1f, 1f));
        {
            Node(wrap, out var card)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((690f, 380f))
                .PaddingV((28f, 24f, 28f, 22f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(14f);
            style.MarbleSlab(card);
            {
                AddCardTitle(card, "KEYBOARD & MOUSE SETTINGS");

                widgets.AddSliderRow(card, "MOUSE SENSITIVITY", LabelWidth,
                    () => (data.Menu.Actions.Settings.Mouse.Sensitivity.X - 0.1f) / 4.9f,
                    SetMouseSensFraction,
                    () => $"{data.Menu.Actions.Settings.Mouse.Sensitivity.X:0.00}x",
                    () => StepMouseSens(-0.05f),
                    () => StepMouseSens(0.05f),
                    "Drag or click bar to adjust mouse look sensitivity (use Advanced Settings for split X / Y).");

                widgets.AddToggleRow(card, "INVERT MOUSE Y", LabelWidth,
                    () => data.Menu.Actions.Settings.Mouse.InvertY,
                    v => data.UpdateSettings(s => s with { Mouse = s.Mouse with { InvertY = v } }),
                    "Invert vertical mouse look.");

                widgets.AddToggleRow(card, "INVERT MOUSE X", LabelWidth,
                    () => data.Menu.Actions.Settings.Mouse.InvertX,
                    v => data.UpdateSettings(s => s with { Mouse = s.Mouse with { InvertX = v } }),
                    "Invert horizontal mouse look.");

                AddDivider(card);
                AddAdvancedAndResetButtons(card, "RESET SETTINGS", AppModernControlsResetKind.KbmSettings);
            }
        }
    }

    private void BuildPadSettings(EntMut parent)
    {
        Node(parent, out var wrap)
            .IsDisabledF(() => !data.IsControllerScreen || !data.IsSettingsTab || data.IsAdvancedSettingsOpen)
            .SizeRelativeV((1f, 1f));
        {
            Node(wrap, out var card)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((740f, 456f))
                .PaddingV((28f, 22f, 28f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(12f);
            style.MarbleSlab(card);
            {
                AddCardTitle(card, "CONTROLLER SETTINGS");

                widgets.AddSliderRow(card, "LOOK SENSITIVITY", LabelWidth,
                    () => (data.Menu.Actions.Settings.Gamepad.Sensitivity.X - 0.1f) / 4.9f,
                    SetPadSensFraction,
                    () => $"{data.Menu.Actions.Settings.Gamepad.Sensitivity.X:0.00}x",
                    () => StepPadSens(-0.05f),
                    () => StepPadSens(0.05f),
                    "Drag or click bar to adjust camera look speed (use Advanced Settings for split X / Y).");

                widgets.AddToggleRow(card, "INVERT LOOK Y", LabelWidth,
                    () => data.Menu.Actions.Settings.Gamepad.InvertY,
                    v => data.UpdateSettings(s => s with { Gamepad = s.Gamepad with { InvertY = v } }),
                    "Invert vertical camera look stick.");

                widgets.AddToggleRow(card, "INVERT LOOK X", LabelWidth,
                    () => data.Menu.Actions.Settings.Gamepad.InvertX,
                    v => data.UpdateSettings(s => s with { Gamepad = s.Gamepad with { InvertX = v } }),
                    "Invert horizontal camera look stick.");

                BuildStickLayoutRow(card);
                BuildGlyphPromptRow(card);
                AddDivider(card);
                AddAdvancedAndResetButtons(card, "RESET TUNING DEFAULTS", AppModernControlsResetKind.ControllerSettings);
            }
        }
    }

    private void BuildStickLayoutRow(EntMut card)
    {
        Node(card, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f)
            .TooltipV("Swap Move and Camera Look thumbstick bindings.");
        {
            AddRowLabel(row, "STICK LAYOUT");
            widgets.AddChoiceBtn(row, "STANDARD (LS MOVE)", 0, () => !data.IsSouthpawStickLayout, () => data.SetStickLayout(false));
            widgets.AddChoiceBtn(row, "SOUTHPAW (RS MOVE)", 1, () => data.IsSouthpawStickLayout, () => data.SetStickLayout(true));
        }
    }

    private void BuildGlyphPromptRow(EntMut card)
    {
        Node(card, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f)
            .TooltipV("Choose which controller button labels appear in menus and HUD prompts.");
        {
            AddRowLabel(row, "BUTTON PROMPTS");
            AddGlyphTab(row, "AUTO", InputGlyphPreference.Auto, 0);
            AddGlyphTab(row, "XBOX", InputGlyphPreference.Xbox, 1);
            AddGlyphTab(row, "PLAYSTATION", InputGlyphPreference.PlayStation, 2);
            AddGlyphTab(row, "NINTENDO", InputGlyphPreference.Nintendo, 3);
            AddGlyphTab(row, "GENERIC", InputGlyphPreference.Generic, 4);
        }
    }

    private void AddGlyphTab(EntMut row, string label, InputGlyphPreference pref, int stagger)
    {
        Node(row, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(pref == InputGlyphPreference.PlayStation ? 1.35f : 1f)
            .TextV(label)
            .OnClickF(() => data.UpdateSettings(s => s with { Gamepad = s.Gamepad with { GlyphPreference = pref } }));
        style.RetroTab(btn, stagger, () => data.Menu.Actions.Settings.Gamepad.GlyphPreference == pref);
        btn.Mutate().FontSizeV(12);
    }

    private void AddAdvancedAndResetButtons(EntMut card, string resetLabel, AppModernControlsResetKind resetKind)
    {
        Node(card, out var adv)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 40f))
            .TextV("ADVANCED SETTINGS")
            .OnClickF(() => data.SetAdvancedSettingsOpen(true));
        style.StoneButton(adv, 3, () => false, false);
        adv.Mutate().FontSizeV(15);

        Node(card, out var resetWrap)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f));
        {
            Node(resetWrap, out var reset)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((240f, 36f))
                .TextV(resetLabel)
                .OnClickF(() => data.Modals.RequestReset(resetKind));
            style.StoneButton(reset, 5, () => false, true);
            reset.Mutate().FontSizeV(14);
        }
    }

    private void AddCardTitle(EntMut card, string text) =>
        Node(card)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .FontV(style.Fonts.Heading)
            .FontSizeV(20)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.BrightGold)
            .TextV(text);

    private void AddRowLabel(EntMut row, string label) =>
        Node(row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((LabelWidth, 38f))
            .FontV(style.Fonts.Heading)
            .FontSizeV(14)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.GoldText)
            .TextV(label);

    private static void AddDivider(EntMut card) =>
        Node(card).SizeRelativeV((1f, 0f)).SizeV((0f, 2f)).ColorV(ArenaRetroPalette.EmptySlotBorder);

    private void SetMouseSensFraction(float frac) =>
        data.UpdateSettings(s =>
        {
            var next = Math.Clamp(MathF.Round((0.1f + frac * 4.9f) * 20f) / 20f, 0.1f, 5f);
            return s with { Mouse = s.Mouse with { Sensitivity = (next, next) } };
        });

    private void StepMouseSens(float delta) =>
        data.UpdateSettings(s =>
        {
            var next = Math.Clamp(MathF.Round((s.Mouse.Sensitivity.X + delta) * 20f) / 20f, 0.1f, 5f);
            return s with { Mouse = s.Mouse with { Sensitivity = (next, next) } };
        });

    private void SetPadSensFraction(float frac) =>
        data.UpdateSettings(s =>
        {
            var next = Math.Clamp(MathF.Round((0.1f + frac * 4.9f) * 20f) / 20f, 0.1f, 5f);
            return s with { Gamepad = s.Gamepad with { Sensitivity = (next, next) } };
        });

    private void StepPadSens(float delta) =>
        data.UpdateSettings(s =>
        {
            var next = Math.Clamp(MathF.Round((s.Gamepad.Sensitivity.X + delta) * 20f) / 20f, 0.1f, 5f);
            return s with { Gamepad = s.Gamepad with { Sensitivity = (next, next) } };
        });
}
