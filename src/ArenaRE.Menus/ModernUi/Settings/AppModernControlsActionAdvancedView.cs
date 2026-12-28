namespace ArenaRE;

/// <summary>Builds the Layer 2 Advanced Action Options sub-panel (Hold/Toggle, Hold Duration, Sensitivity, Invert X/Y).</summary>
[App]
public class AppModernControlsActionAdvancedView(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsData data)
{
    /// <summary>Populates <paramref name="body"/> with per-action option controls for <paramref name="def"/>.</summary>
    public void Build(EntMut body, InputActionDefinition def)
    {
        var id = def.Id;
        Node(body, out var card)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((16f, 14f, 16f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(12f);
        style.GoldFramedBox(card, () => false);
        {
            if (def.Kind == InputActionKind.Digital)
                BuildDigitalOptions(card, def, id);
            else BuildAnalogOptions(card, def, id);
        }
    }

    private void BuildDigitalOptions(EntMut card, InputActionDefinition def, InputActionId id)
    {
        Node(card, out var modeRow)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        {
            Node(modeRow)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((176f, 38f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.GoldText)
                .TextV("BEHAVIOR MODE");
            widgets.AddChoiceBtn(modeRow, "HOLD", 0,
                () => def.Options.Behavior == InputBehaviorMode.Hold,
                () => data.Menu.SetActionOptions(id, def.Options with { Behavior = InputBehaviorMode.Hold }));
            widgets.AddChoiceBtn(modeRow, "TOGGLE", 1,
                () => def.Options.Behavior == InputBehaviorMode.Toggle,
                () => data.Menu.SetActionOptions(id, def.Options with { Behavior = InputBehaviorMode.Toggle }));
        }

        widgets.AddSliderRow(card, "HOLD DURATION", 176f,
            () => (def.Options.HoldMinSeconds - 0.05f) / 1.95f,
            f => SetHoldSeconds(def, Math.Clamp(MathF.Round((0.05f + f * 1.95f) * 20f) / 20f, 0.05f, 2f)),
            () => $"{def.Options.HoldMinSeconds:0.00} s",
            () => StepHoldSeconds(def, -0.05f),
            () => StepHoldSeconds(def, 0.05f),
            "Minimum hold time in seconds for long-hold gesture detection.");
    }

    private void BuildAnalogOptions(EntMut card, InputActionDefinition def, InputActionId id)
    {
        widgets.AddSliderRow(card, "ACTION SENSITIVITY", 176f,
            () => (def.Options.Sensitivity - 0.1f) / 4.9f,
            f => SetActionSens(def, Math.Clamp(MathF.Round((0.1f + f * 4.9f) * 20f) / 20f, 0.1f, 5f)),
            () => $"{def.Options.Sensitivity:0.00}x",
            () => StepActionSens(def, -0.05f),
            () => StepActionSens(def, 0.05f),
            "Per-action sensitivity multiplier stacked on global sensitivity.");

        widgets.AddToggleRow(card, "INVERT X", 176f,
            () => def.Options.InvertX,
            v => data.Menu.SetActionOptions(id, def.Options with { InvertX = v }),
            "Invert horizontal output for this action only.");

        if (def.Kind == InputActionKind.Vector2)
        {
            widgets.AddToggleRow(card, "INVERT Y", 176f,
                () => def.Options.InvertY,
                v => data.Menu.SetActionOptions(id, def.Options with { InvertY = v }),
                "Invert vertical output for this action only.");
        }
    }

    private void SetHoldSeconds(InputActionDefinition def, float value) =>
        data.Menu.SetActionOptions(def.Id, def.Options with { HoldMinSeconds = value });

    private void StepHoldSeconds(InputActionDefinition def, float delta) =>
        SetHoldSeconds(def, Math.Clamp(MathF.Round((def.Options.HoldMinSeconds + delta) * 20f) / 20f, 0.05f, 2f));

    private void SetActionSens(InputActionDefinition def, float value) =>
        data.Menu.SetActionOptions(def.Id, def.Options with { Sensitivity = value });

    private void StepActionSens(InputActionDefinition def, float delta) =>
        SetActionSens(def, Math.Clamp(MathF.Round((def.Options.Sensitivity + delta) * 20f) / 20f, 0.1f, 5f));
}
