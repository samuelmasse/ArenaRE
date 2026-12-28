namespace ArenaRE;

/// <summary>Builds the Layer 2 centered Action Modal over the dimmed Controls screen.</summary>
[App]
public class AppModernControlsActionModalView(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsActionAdvancedView advancedOptions,
    AppModernControlsData data)
{
    /// <summary>Mounts the Layer 2 Action Modal overlay under <paramref name="dim"/>.</summary>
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
                    Rebuild(body);
                }
            });
        {
            Node(over, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((656f, 476f))
                .PaddingV((24f, 24f, 24f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.OrnateMarbleWindow(box, false);
            {
                Node(box, out body)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSizingV(InnerSizing.VerticalWeight)
                    .InnerSpacingV(10f);

                BuildModalFooter(box);
            }
        }
    }

    private bool IsVisible() =>
        data.Modals.ActionTarget.HasValue
        && data.Modals.BindingSlot < 0
        && !data.Modals.IsCatalogOpen
        && !data.IsCapturing
        && !data.HasConflict
        && data.Modals.ConfirmResetKind == AppModernControlsResetKind.None;

    private void Rebuild(EntMut body)
    {
        NodesClear(body);

        if (!data.Modals.ActionTarget.HasValue || !data.Menu.Actions.TryGetDefinition(data.Modals.ActionTarget.Value, out var def))
            return;

        if (data.Modals.IsActionAdvancedOpen)
        {
            BuildHeader(body, $"{def.DisplayName.ToUpperInvariant()} - OPTIONS", () => data.Modals.SetActionAdvanced(false));
            advancedOptions.Build(body, def);
            return;
        }

        BuildMainActionBody(body, def);
    }

    private void BuildMainActionBody(EntMut body, InputActionDefinition def)
    {
        var id = def.Id;
        var allowAnalog = def.Kind is InputActionKind.Axis or InputActionKind.Vector2;
        BuildHeader(body, def.DisplayName.ToUpperInvariant(), data.Modals.CloseAll);

        Node(body, out var typeRow)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(8f);
        {
            Node(typeRow, out var pill)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .ColorV(ArenaRetroPalette.RecessedBlack)
                .FontV(style.Fonts.Mono)
                .FontSizeV(12)
                .TextPaddingV((10f, 0f, 10f, 0f))
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV($"Input Type: {data.Menu.GetActionShapeLabel(def)}");
            ArenaRetroStyle.AddSolidBorder(pill, ArenaRetroPalette.EmptySlotBorder, 1.5f);

            if (def.Kind == InputActionKind.Digital && AppModernControlsCatalog.IsHoldStyleAction(id))
                BuildInlineHoldToggle(typeRow, def);
        }

        BuildBindingsSection(body, def, allowAnalog);
        BuildActionButtons(body, def);
    }

    private void BuildInlineHoldToggle(EntMut row, InputActionDefinition def)
    {
        var id = def.Id;
        var isToggle = def.Options.Behavior == InputBehaviorMode.Toggle;
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((136f, 26f))
            .TextV(isToggle ? "MODE: TOGGLE" : "MODE: HOLD")
            .TooltipV("Toggle latches active on first tap and clears on second tap.")
            .OnClickF(() => data.Menu.ToggleBehavior(id));
        style.RetroTab(btn, 2, () => isToggle);
        btn.Mutate().FontSizeV(12);
    }

    private void BuildBindingsSection(EntMut body, InputActionDefinition def, bool allowAnalog)
    {
        var matchingSlots = CollectMatchingSlots(def);
        BuildBindingsHeader(body, def.Id, matchingSlots.Count, allowAnalog);

        Node(body, out var list)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(6f);

        if (matchingSlots.Count == 0)
        {
            Node(list)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .FontV(style.Fonts.Body)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.DimLogGold)
                .TextV("No bindings on this device. Click + ADD KEY or + PICK INPUT.");
            return;
        }

        var limit = Math.Min(matchingSlots.Count, 5);

        for (var i = 0; i < limit; i++)
            BuildBindingRow(list, def, matchingSlots[i], allowAnalog);
    }

    private void BuildBindingsHeader(EntMut body, InputActionId id, int count, bool allowAnalog)
    {
        Node(body, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        {
            Node(bar)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.GoldText)
                .TextV($"BINDINGS ({count})");

            AddSmallStoneBtn(bar, data.IsControllerScreen ? "+ ADD BINDING" : "+ ADD KEY", 132f, 0, false,
                () => data.BeginRebind(id, -1, allowAnalog));
            AddSmallStoneBtn(bar, "+ PICK INPUT", 128f, 1, false,
                () => data.Modals.OpenCatalog(id, -1, -1, data.IsControllerScreen));
        }
    }

    private void BuildBindingRow(EntMut list, InputActionDefinition def, int slot, bool allowAnalog)
    {
        var id = def.Id;
        var binding = def.Bindings[slot];
        var hasProc = !binding.Processors.IsDefault || binding.Kind == InputBindingKind.Sequence
            || data.Menu.IsLayoutCharBinding(binding);

        Node(list, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 42f))
            .PaddingV((10f, 5f, 8f, 5f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f)
            .IsSelectableV(true)
            .OnSecondaryClickF(() => data.OpenBindingModal(id, slot));
        style.GoldFramedBox(row, () => false, () => row.IsHoveredR);
        {
            Node(row, out var badge)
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
                .TextV(data.Menu.Prompts.FormatBinding(binding));
            ArenaRetroStyle.AddSolidBorder(badge, ArenaRetroPalette.SlotGoldBorder, 1.5f);

            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Mono)
                .FontSizeV(13)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV(binding.FormatToken());

            AddSmallStoneBtn(row, "REBIND", 84f, 2, false, () => data.BeginRebind(id, slot, allowAnalog));
            AddSmallStoneBtn(row, "x", 32f, 3, true, () => data.Menu.RemoveBinding(id, slot));
            widgets.AddIconButton(row, widgets.Icons.Gear,
                hasProc ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.GoldText, hasProc,
                "Configure Key Match, Modifiers, Sequence, Input Catalog, or analog overrides.",
                () => data.OpenBindingModal(id, slot));
        }
    }

    private void BuildActionButtons(EntMut body, InputActionDefinition def)
    {
        var id = def.Id;
        Node(body, out var adv)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .TextV("ADVANCED ACTION OPTIONS")
            .TooltipV("Hold/Toggle behavior, Hold Duration, per-action Sensitivity, and Invert X / Y.")
            .OnClickF(() => data.Modals.SetActionAdvanced(true));
        style.StoneButton(adv, 4, () => false, false);
        adv.Mutate().FontSizeV(15);

        Node(body, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            if (def.Options.AllowUnbind)
            {
                Node(row, out var unbind).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextV("UNBIND ALL").OnClickF(() => data.Menu.ClearBindings(id));
                style.StoneButton(unbind, 5, () => false, true);
                unbind.Mutate().FontSizeV(14);
            }

            Node(row, out var reset).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                .TextV("RESET ACTION").OnClickF(() => data.Menu.ResetAction(id));
            style.StoneButton(reset, 6, () => false, false);
            reset.Mutate().FontSizeV(14);
        }
    }

    private void BuildHeader(EntMut body, string title, Action onBack)
    {
        Node(body, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(row).SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Heading).FontSizeV(20)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.BrightGold).TextV(title);
            AddSmallStoneBtn(row, AppGamepadGlyphs.FormatBackButton(data.IsGamepadHintActive, style.ActiveGlyphStyle),
                132f, 0, false, onBack);
        }
    }

    private void BuildModalFooter(EntMut box)
    {
        Node(box, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 30f))
            .PaddingV((8f, 2f, 8f, 2f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(14f);
        style.GranitePanel(footer, false);

        Node(footer, out var mainHints)
            .IsDisabledF(() => data.IsGamepadHintActive || data.Modals.IsActionAdvancedOpen)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(14f);
        style.AddKeycapPrompt(mainHints, "Click", "Rebind");
        style.AddKeycapPrompt(mainHints, "R-Click / Gear", "Binding Options");
        style.AddKeycapPrompt(mainHints, "Esc", "Back");

        Node(footer, out var advHints)
            .IsDisabledF(() => data.IsGamepadHintActive || !data.Modals.IsActionAdvancedOpen)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(14f);
        style.AddKeycapPrompt(advHints, "Drag / Click", "Adjust");
        style.AddKeycapPrompt(advHints, "Esc", "Back to Action");

        Node(footer, out var padHints)
            .IsDisabledF(() => !data.IsGamepadHintActive)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(14f);
        style.AddGamepadPrompt(padHints, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Select");
        style.AddGamepadPrompt(padHints, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back");
    }

    private void AddSmallStoneBtn(EntMut row, string label, float width, int stagger, bool danger, Action onClick)
    {
        Node(row, out var btn).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((width, 32f))
            .AlignmentV(Alignment.Vertical).TextV(label).OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, danger);
        btn.Mutate().FontSizeV(13);
    }

    private List<int> CollectMatchingSlots(InputActionDefinition def)
    {
        var slots = new List<int>(def.Bindings.Length);

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad == data.IsControllerScreen)
                slots.Add(i);
        }

        return slots;
    }
}
