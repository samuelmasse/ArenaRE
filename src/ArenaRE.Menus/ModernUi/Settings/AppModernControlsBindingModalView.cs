namespace ArenaRE;

/// <summary>Builds the Layer 3 centered Binding Options Modal for one binding slot.</summary>
[App]
public class AppModernControlsBindingModalView(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsData data)
{
    /// <summary>Mounts the Layer 3 Binding Options Modal overlay under <paramref name="dim"/>.</summary>
    public void Build(EntMut dim)
    {
        var lastRev = -1L;
        EntMut body = default;

        Node(dim, out var over)
            .IsFloatingV(true)
            .IsDisabledF(() => !IsVisible())
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim)
            .OnUpdateF(() =>
            {
                if (!IsVisible())
                    return;

                if (lastRev != data.CombinedRevision)
                {
                    lastRev = data.CombinedRevision;
                    RebuildBindingBody(body);
                }
            });
        {
            Node(over, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((656f, 476f))
                .PaddingV((24f, 26f, 24f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.OrnateMarbleWindow(box, false);
            {
                Node(box, out body)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(10f);
            }
        }
    }

    private bool IsVisible() =>
        data.Modals.ActionTarget.HasValue
        && data.Modals.BindingSlot >= 0
        && !data.Modals.IsCatalogOpen
        && !data.IsCapturing
        && !data.HasConflict;

    private void RebuildBindingBody(EntMut body)
    {
        NodesClear(body);

        if (!data.Modals.ActionTarget.HasValue
            || !data.Menu.Actions.TryGetDefinition(data.Modals.ActionTarget.Value, out var def)
            || (uint)data.Modals.BindingSlot >= (uint)def.Bindings.Length)
            return;

        var id = def.Id;
        var slot = data.Modals.BindingSlot;
        var binding = def.Bindings[slot];
        var procs = binding.Processors;
        var title = $"BINDING: {data.Menu.Prompts.FormatBinding(binding)} ({binding.FormatToken()})";

        BuildHeader(body, def.DisplayName.ToUpperInvariant(), title);

        if (data.Menu.CanTogglePhysicalChar(binding))
            BuildKeyMatchRow(body, id, slot, binding);

        if (!binding.IsGamepad)
            BuildModifierMatchRow(body, id, slot, procs);

        if (binding.Kind is InputBindingKind.Single or InputBindingKind.Sequence && def.Kind == InputActionKind.Digital)
            BuildSequenceRow(body, id, slot, binding);

        if (IsAnalogRelevant(def, binding))
            BuildAnalogProcessorRows(body, id, slot, procs);

        BuildCatalogAndSideRow(body, id, slot, binding);

        Node(body, out var done)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .TextV("DONE")
            .OnClickF(data.Modals.CloseBinding);
        style.StoneButton(done, 1, () => true, false);
        done.Mutate().FontSizeV(16);
    }

    private void BuildKeyMatchRow(EntMut body, InputActionId id, int slot, InputBinding binding)
    {
        var isChar = data.Menu.IsLayoutCharBinding(binding);
        Node(body, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f)
            .TooltipV("Physical Key.* follows key position across layouts; Printed Char.* follows printed letter.");
        {
            AddLabel(row, "KEY MATCH", 156f);
            widgets.AddChoiceBtn(row, "PHYSICAL (KEY.*)", 0, () => !isChar,
                () => { if (isChar) data.Menu.ToggleBindingPhysicalChar(id, slot); });
            widgets.AddChoiceBtn(row, "PRINTED (CHAR.*)", 1, () => isChar,
                () => { if (!isChar) data.Menu.ToggleBindingPhysicalChar(id, slot); });
        }
    }

    private void BuildModifierMatchRow(EntMut body, InputActionId id, int slot, InputBindingProcessors procs)
    {
        Node(body, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f)
            .TooltipV("Exact blocks extra modifiers; Permissive allows extra modifiers such as Shift while running.");
        {
            AddLabel(row, "MODIFIERS", 156f);
            widgets.AddChoiceBtn(row, "INHERIT", 0, () => !procs.ModifierMatch.HasValue,
                () => data.Menu.SetBindingProcessors(id, slot, procs with { ModifierMatch = null }));
            widgets.AddChoiceBtn(row, "EXACT", 1, () => procs.ModifierMatch == InputModifierMatch.Exact,
                () => data.Menu.SetBindingProcessors(id, slot, procs with { ModifierMatch = InputModifierMatch.Exact }));
            widgets.AddChoiceBtn(row, "PERMISSIVE", 2, () => procs.ModifierMatch == InputModifierMatch.Permissive,
                () => data.Menu.SetBindingProcessors(id, slot, procs with { ModifierMatch = InputModifierMatch.Permissive }));
        }
    }

    private void BuildSequenceRow(EntMut body, InputActionId id, int slot, InputBinding binding)
    {
        var glyph = data.Menu.Actions.Devices.ResolveGlyphStyle(data.Menu.Actions.Settings.Gamepad.GlyphPreference);
        Node(body, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(6f)
            .TooltipV("Chain multiple sequential presses (for example Ctrl+K, A).");
        {
            AddLabel(row, "SEQUENCE", 156f);

            for (var i = 0; i < binding.Steps.Length; i++)
            {
                var stepIdx = i;
                var label = data.Menu.Prompts.FormatStep(binding.Steps[stepIdx], glyph);
                AddSequenceStepBadge(row, label);

                if (binding.Kind == InputBindingKind.Sequence)
                {
                    Node(row, out var del)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .SizeRelativeV(Vec2.Zero)
                        .SizeV((24f, 28f))
                        .AlignmentV(Alignment.Vertical)
                        .TextV("x")
                        .OnClickF(() => data.Menu.RemoveSequenceStep(id, slot, stepIdx));
                    style.StoneButton(del, 2, () => false, true);
                    del.Mutate().FontSizeV(12);
                }
            }

            Node(row, out var add)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((148f, 30f))
                .AlignmentV(Alignment.Vertical)
                .TextV("+ ADD NEXT STEP")
                .OnClickF(() => data.BeginSequenceStep(id, slot));
            style.StoneButton(add, 3, () => false, false);
            add.Mutate().FontSizeV(12);
        }
    }

    private void AddSequenceStepBadge(EntMut row, string label)
    {
        Node(row, out var cap)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .AlignmentV(Alignment.Vertical)
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .FontV(style.Fonts.Mono)
            .FontSizeV(13)
            .TextPaddingV((8f, 0f, 8f, 0f))
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold)
            .TextV(label);
        ArenaRetroStyle.AddSolidBorder(cap, ArenaRetroPalette.SlotGoldBorder, 1.5f);
    }

    private void BuildAnalogProcessorRows(EntMut body, InputActionId id, int slot, InputBindingProcessors procs)
    {
        widgets.AddSliderRow(body, "SCALE", 156f,
            () => (procs.Scale - 0.1f) / 4.9f,
            f => SetBindingScale(id, slot, procs, Math.Clamp(MathF.Round((0.1f + f * 4.9f) * 10f) / 10f, 0.1f, 5f)),
            () => $"{procs.Scale:0.00}x",
            () => StepBindingScale(id, slot, procs, -0.1f),
            () => StepBindingScale(id, slot, procs, 0.1f),
            "Per-binding analog scale multiplier.");

        widgets.AddToggleRow(body, "INVERT BINDING", 156f, () => procs.Invert,
            v => data.Menu.SetBindingProcessors(id, slot, procs with { Invert = v }),
            "Invert this binding's axis or vertical stick component.");

        widgets.AddSliderRow(body, "INNER DEADZONE", 156f,
            () => (procs.DeadzoneInner ?? 0f) / 0.6f,
            f => SetBindingDeadzone(id, slot, procs, true, MathF.Round(f * 0.6f * 50f) / 50f),
            () => procs.DeadzoneInner.HasValue ? $"{(int)MathF.Round(procs.DeadzoneInner.Value * 100f)}%" : "INHERIT",
            () => StepBindingDeadzone(id, slot, procs, true, -0.02f),
            () => StepBindingDeadzone(id, slot, procs, true, 0.02f),
            "Per-binding inner deadzone override (drag to 0% to inherit global).");

        widgets.AddSliderRow(body, "OUTER DEADZONE", 156f,
            () => ((procs.DeadzoneOuter ?? 1f) - 0.4f) / 0.6f,
            f => SetBindingDeadzone(id, slot, procs, false, MathF.Round((0.4f + f * 0.6f) * 50f) / 50f),
            () => procs.DeadzoneOuter.HasValue ? $"{(int)MathF.Round(procs.DeadzoneOuter.Value * 100f)}%" : "INHERIT",
            () => StepBindingDeadzone(id, slot, procs, false, -0.02f),
            () => StepBindingDeadzone(id, slot, procs, false, 0.02f),
            "Per-binding outer deadzone override (drag to 100% to inherit global).");

        widgets.AddSliderRow(body, "CURVE EXPONENT", 156f,
            () => ((procs.CurveExponent ?? 0.4f) - 0.4f) / 3.6f,
            f => SetBindingCurve(id, slot, procs, MathF.Round((0.4f + f * 3.6f) * 10f) / 10f),
            () => procs.CurveExponent.HasValue ? $"{procs.CurveExponent.Value:0.00}" : "INHERIT",
            () => StepBindingCurve(id, slot, procs, -0.1f),
            () => StepBindingCurve(id, slot, procs, 0.1f),
            "Per-binding response curve exponent (drag below 0.5 to inherit global).");
    }

    private void BuildCatalogAndSideRow(EntMut body, InputActionId id, int slot, InputBinding binding)
    {
        Node(body, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(row, out var cat)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextV("INPUT CATALOG")
                .TooltipV("Pick Escape, PrintScreen, Char.*, Mouse.Delta, Pad.Guide, or Joy.* directly.")
                .OnClickF(() => data.Modals.OpenCatalog(id, slot, -1, data.IsControllerScreen));
            style.StoneButton(cat, 4, () => false, false);
            cat.Mutate().FontSizeV(14);

            if (data.Menu.CanChangeModifierSide(binding))
            {
                var side = data.Menu.GetModifierSide(binding);
                var next = side switch
                {
                    InputModifierSide.Either => InputModifierSide.Left,
                    InputModifierSide.Left => InputModifierSide.Right,
                    _ => InputModifierSide.Either,
                };
                Node(row, out var sideBtn)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextV($"MODIFIER SIDE: {side.ToString().ToUpperInvariant()}")
                    .TooltipV("Cycle between Either, Left-only, and Right-only modifier matching.")
                    .OnClickF(() => data.Menu.SetBindingModifierSide(id, slot, next));
                style.StoneButton(sideBtn, 5, () => false, false);
                sideBtn.Mutate().FontSizeV(14);
            }
        }
    }

    private void BuildHeader(EntMut parent, string subtitle, string title)
    {
        Node(parent, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(bar, out var titles).SizeRelativeV((0f, 1f)).SizeWeightV(1f).InnerLayoutV(InnerLayout.VerticalList);
            {
                Node(titles).SizeRelativeV((1f, 0f)).SizeV((0f, 16f)).FontV(style.Fonts.Heading).FontSizeV(11)
                    .TextColorV(ArenaRetroPalette.MutedGold).TextV(subtitle);
                Node(titles).SizeRelativeV((1f, 0f)).SizeV((0f, 26f)).FontV(style.Fonts.Heading).FontSizeV(18)
                    .TextColorV(ArenaRetroPalette.BrightGold).TextV(title);
            }

            Node(bar, out var back)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((118f, 34f))
                .AlignmentV(Alignment.Vertical)
                .TextF(() => AppGamepadGlyphs.FormatBackButton(data.IsGamepadHintActive, style.ActiveGlyphStyle))
                .OnClickF(data.Modals.CloseBinding);
            style.StoneButton(back, 0, () => false, false);
            back.Mutate().FontSizeV(13);
        }
    }

    private void AddLabel(EntMut row, string text, float width) =>
        Node(row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((width, 38f))
            .FontV(style.Fonts.Heading).FontSizeV(14).TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.GoldText).TextV(text);

    private static bool IsAnalogRelevant(InputActionDefinition def, InputBinding binding) =>
        def.Kind is InputActionKind.Axis or InputActionKind.Vector2
        || binding.Primary.Source is InputSourceKind.GamepadAxis or InputSourceKind.GamepadStick
            or InputSourceKind.MouseWheelY or InputSourceKind.MouseWheelX or InputSourceKind.MouseDelta;

    private void SetBindingDeadzone(InputActionId id, int slot, InputBindingProcessors procs, bool inner, float value)
    {
        if (inner)
        {
            var next = value < 0.01f ? (float?)null : Math.Clamp(value, 0.02f, 0.6f);
            data.Menu.SetBindingProcessors(id, slot, procs with { DeadzoneInner = next });
        }
        else
        {
            var next = value >= 0.99f ? (float?)null : Math.Clamp(value, 0.4f, 0.98f);
            data.Menu.SetBindingProcessors(id, slot, procs with { DeadzoneOuter = next });
        }
    }

    private void StepBindingDeadzone(InputActionId id, int slot, InputBindingProcessors procs, bool inner, float delta)
    {
        var cur = inner ? (procs.DeadzoneInner ?? 0f) : (procs.DeadzoneOuter ?? 1f);
        SetBindingDeadzone(id, slot, procs, inner, MathF.Round((cur + delta) * 50f) / 50f);
    }

    private void SetBindingCurve(InputActionId id, int slot, InputBindingProcessors procs, float value) =>
        data.Menu.SetBindingProcessors(id, slot, procs with { CurveExponent = value < 0.5f ? null : Math.Clamp(value, 0.5f, 4f) });

    private void StepBindingCurve(InputActionId id, int slot, InputBindingProcessors procs, float delta) =>
        SetBindingCurve(id, slot, procs, MathF.Round(((procs.CurveExponent ?? 0.4f) + delta) * 10f) / 10f);

    private void SetBindingScale(InputActionId id, int slot, InputBindingProcessors procs, float value) =>
        data.Menu.SetBindingProcessors(id, slot, procs with { Scale = value });

    private void StepBindingScale(InputActionId id, int slot, InputBindingProcessors procs, float delta) =>
        SetBindingScale(id, slot, procs, Math.Clamp(MathF.Round((procs.Scale + delta) * 10f) / 10f, 0.1f, 5f));
}
