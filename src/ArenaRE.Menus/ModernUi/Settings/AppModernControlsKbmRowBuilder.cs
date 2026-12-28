namespace ArenaRE;

/// <summary>Builds individual KBM action rows and indented composite direction sub-rows for Modern Controls.</summary>
[App]
public class AppModernControlsKbmRowBuilder(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsData data)
{
    /// <summary>Rebuilds the visible windowed rows inside <paramref name="container"/>.</summary>
    public void RebuildRows(EntMut container)
    {
        NodesClear(container);
        var scroll = data.KbmScroll;

        if (scroll.VisibleCount == 0)
        {
            Node(container)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV("No matching actions found.");
            return;
        }

        for (var i = 0; i < scroll.VisibleCount; i++)
        {
            var row = data.KbmRows[scroll.ScrollOffset + i];

            if (row.IsSubRow) BuildCompositeSubRow(container, row, i);
            else BuildActionRow(container, row, i);
        }
    }

    private void BuildActionRow(EntMut container, AppModernControlsListRow entry, int visibleSlot)
    {
        var def = entry.Definition;
        var id = def.Id;
        var isModified = data.Menu.IsActionModified(id);
        var hasAdv = data.Menu.HasAdvancedConfig(id);
        var allowAnalog = def.Kind is InputActionKind.Axis or InputActionKind.Vector2;
        var primarySlot = FindFirstKbmSlot(def);

        Node(container, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 40f))
            .PaddingV((10f, 4f, 8f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TooltipV(entry.IsExpandable
                ? "Click to expand or collapse directional keys. Right-click for options."
                : "Click anywhere to rebind. Right-click or click gear for options.")
            .OnClickF(() =>
            {
                if (entry.IsExpandable) data.ToggleExpanded(id);
                else data.BeginRebind(id, primarySlot, allowAnalog);
            })
            .OnSecondaryClickF(() => data.OpenActionModal(id));
        widgets.StyleListRow(row, () => style.IsHighlighted(row, () => data.KbmScroll.SelectedSlot == visibleSlot), false);
        {
            if (entry.IsExpandable)
                BuildExpandToggle(row, id, entry.IsExpanded);

            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(isModified ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.FocusText)
                .TextV(def.DisplayName);

            BuildKbmActionChips(row, def, entry.IsExpandable);
            BuildActionRowIcons(row, id, isModified, hasAdv);
        }
    }

    private void BuildActionRowIcons(EntMut row, InputActionId id, bool isModified, bool hasAdv)
    {
        if (isModified)
        {
            widgets.AddIconButton(row, widgets.Icons.Reset, ArenaRetroPalette.FocusText, false,
                "Reset this action to default.", () => data.Menu.ResetAction(id));
        }

        widgets.AddIconButton(row, widgets.Icons.Gear,
            hasAdv ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.GoldText, hasAdv,
            "Action options, advanced settings, and input catalog.", () => data.OpenActionModal(id));
    }

    private void BuildExpandToggle(EntMut row, InputActionId id, bool expanded)
    {
        Node(row, out var toggle)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((24f, 30f))
            .AlignmentV(Alignment.Vertical)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TooltipV("Expand or collapse individual directional keys.")
            .OnClickF(() => data.ToggleExpanded(id));
        Node(toggle)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((12f, 12f))
            .TextureV(expanded ? widgets.Icons.ArrowDown : widgets.Icons.ArrowRight)
            .TextureColorV(ArenaRetroPalette.BrightGold);
    }

    private void BuildKbmActionChips(EntMut row, InputActionDefinition def, bool isExpandable)
    {
        var id = def.Id;
        var allowAnalog = def.Kind is InputActionKind.Axis or InputActionKind.Vector2;
        var count = 0;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            var b = def.Bindings[i];

            if (b.IsGamepad)
                continue;

            var slot = i;
            var label = FormatKbmChipLabel(b);
            count++;

            if (isExpandable)
                BuildExpandableSummaryBadge(row, id, slot, label);
            else
            {
                widgets.AddKbmChip(row, label, "Left-click to rebind. Right-click for binding options.",
                    () => data.BeginRebind(id, slot, allowAnalog),
                    () => data.Menu.RemoveBinding(id, slot),
                    () => data.OpenBindingModal(id, slot));
            }
        }

        if (count == 0)
            AddUnboundLabel(row);

        if (!isExpandable)
            widgets.AddPlusChip(row, "Add another key or mouse binding.", () => data.BeginRebind(id, -1, allowAnalog));
    }

    private void BuildExpandableSummaryBadge(EntMut row, InputActionId id, int slot, string label)
    {
        Node(row, out var badge)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .AlignmentV(Alignment.Vertical)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .FontV(style.Fonts.Mono)
            .FontSizeV(13)
            .TextPaddingV((8f, 0f, 8f, 0f))
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold)
            .TextV(label)
            .TooltipV("Click to expand directions. Right-click for binding options.")
            .OnClickF(() => data.ToggleExpanded(id))
            .OnSecondaryClickF(() => data.OpenBindingModal(id, slot));
        ArenaRetroStyle.AddSolidBorder(badge, ArenaRetroPalette.SlotGoldBorder, 1.5f);
    }

    private void BuildCompositeSubRow(EntMut container, AppModernControlsListRow entry, int visibleSlot)
    {
        var def = entry.Definition;
        var id = def.Id;
        var step = entry.StepIndex;
        var primaryStepSlot = FindPrimaryCompositeSlot(def, step);

        Node(container, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((38f, 3f, 8f, 3f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TooltipV($"Click anywhere to rebind {entry.StepLabel}.")
            .OnClickF(() => data.BeginRebindStep(id, primaryStepSlot, step));
        widgets.StyleListRow(row, () => style.IsHighlighted(row, () => data.KbmScroll.SelectedSlot == visibleSlot), true);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV($"- {entry.StepLabel}");

            var firstEmptySlot = BuildCompositeStepChips(row, def, step, entry.StepLabel);
            widgets.AddPlusChip(row, $"Add key for {entry.StepLabel}.", () => data.BeginRebindStep(id, firstEmptySlot, step));
        }
    }

    private static int FindFirstKbmSlot(InputActionDefinition def)
    {
        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (!def.Bindings[i].IsGamepad)
                return i;
        }

        return -1;
    }

    private static int FindPrimaryCompositeSlot(InputActionDefinition def, int step)
    {
        var expectedKind = def.Kind == InputActionKind.Axis ? InputBindingKind.AxisComposite : InputBindingKind.Vector2Composite;
        var fallbackEmpty = -1;

        for (var b = 0; b < def.Bindings.Length; b++)
        {
            var binding = def.Bindings[b];

            if (binding.IsGamepad || binding.Kind != expectedKind || step >= binding.Steps.Length)
                continue;

            if (!binding.Steps[step].IsEmpty)
                return b;

            if (fallbackEmpty < 0)
                fallbackEmpty = b;
        }

        return fallbackEmpty;
    }

    private int BuildCompositeStepChips(EntMut row, InputActionDefinition def, int step, string stepLabel)
    {
        var expectedKind = def.Kind == InputActionKind.Axis ? InputBindingKind.AxisComposite : InputBindingKind.Vector2Composite;
        var firstEmptySlot = -1;

        for (var b = 0; b < def.Bindings.Length; b++)
        {
            var binding = def.Bindings[b];

            if (binding.IsGamepad || binding.Kind != expectedKind || step >= binding.Steps.Length)
                continue;

            if (binding.Steps[step].IsEmpty)
            {
                if (firstEmptySlot < 0) firstEmptySlot = b;
                continue;
            }

            var slot = b;
            var keyText = data.Menu.Prompts.FormatStep(binding.Steps[step], GamepadGlyphStyle.Generic);
            widgets.AddKbmChip(row, keyText, $"Click to rebind {stepLabel}.",
                () => data.BeginRebindStep(def.Id, slot, step),
                () => data.Menu.ClearCompositeStep(def.Id, slot, step),
                () => data.OpenBindingModal(def.Id, slot));
        }

        return firstEmptySlot;
    }

    private void AddUnboundLabel(EntMut row) =>
        Node(row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((80f, 28f))
            .AlignmentV(Alignment.Vertical)
            .FontV(style.Fonts.Mono)
            .FontSizeV(12)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.DimLogGold)
            .TextV("Unbound");

    private string FormatKbmChipLabel(InputBinding binding)
    {
        if (binding.Equals(InputBinding.Wasd())) return "WASD";
        if (binding.Equals(InputBinding.Arrows())) return "Arrows";
        return data.Menu.Prompts.FormatBinding(binding);
    }
}
