namespace ArenaRE;

/// <summary>Builds the Controller <c>BUTTONS &amp; STICKS</c> 2-column couch-readable grid with multi-glyph chips and stick swap.</summary>
[App]
public class AppModernControlsPadListView(
    ArenaRetroStyle style,
    AppModernControlsWidgets widgets,
    AppModernControlsData data)
{
    /// <summary>Mounts the Controller Buttons &amp; Sticks body under <paramref name="parent"/>.</summary>
    public void Build(EntMut parent)
    {
        var lastRev = -1L;
        EntMut leftCol = default;
        EntMut rightCol = default;

        Node(parent, out var root)
            .IsDisabledF(() => !data.IsControllerScreen || data.IsSettingsTab)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f)
            .OnUpdateF(() =>
            {
                if (!data.IsControllerScreen || data.IsSettingsTab)
                    return;

                if (lastRev != data.CombinedRevision)
                {
                    lastRev = data.CombinedRevision;
                    RebuildColumn(leftCol, 0);
                    RebuildColumn(rightCol, AppModernControlsData.PadRowsPerColumn);
                }
            });
        {
            Node(root, out var cols)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(14f)
                .IsScrollableV(true)
                .OnScrollF(w => { if (MathF.Abs(w.Y) >= 0.5f) data.StepPadPage(w.Y > 0 ? -1 : 1); });
            {
                BuildColumnSlab(cols, out leftCol);
                BuildColumnSlab(cols, out rightCol);
            }

            BuildBottomBar(root);
        }
    }

    private void BuildColumnSlab(EntMut cols, out EntMut col)
    {
        Node(cols, out col)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((12f, 10f, 12f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(7f);
        style.MarbleSlab(col);
    }

    private void RebuildColumn(EntMut col, int startSlot)
    {
        NodesClear(col);
        var vis = data.GetPadVisibleCount();

        for (var r = 0; r < AppModernControlsData.PadRowsPerColumn; r++)
        {
            var slot = startSlot + r;

            if (slot >= vis)
                break;

            var def = data.GetPadActionAt(slot);

            if (def != null)
                BuildPadRow(col, def, slot);
        }
    }

    private void BuildPadRow(EntMut col, InputActionDefinition def, int slot)
    {
        var id = def.Id;
        var allowAnalog = def.Kind is InputActionKind.Axis or InputActionKind.Vector2;
        var primarySlot = FindFirstPadSlot(def);
        var hasAdv = data.Menu.HasAdvancedConfig(id);

        Node(col, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 48f))
            .PaddingV((12f, 6f, 8f, 6f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TooltipV("Click to rebind on controller. Right-click or click gear for options.")
            .OnClickF(() => { data.SetPadSelectedSlot(slot); data.BeginRebind(id, primarySlot, allowAnalog); })
            .OnSecondaryClickF(() => data.OpenActionModal(id));
        widgets.StyleListRow(row, () => style.IsHighlighted(row, () => data.PadSelectedSlot == slot), false);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextV(def.DisplayName);

            BuildPadChips(row, def, allowAnalog);

            widgets.AddIconButton(row, widgets.Icons.Gear,
                hasAdv ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.GoldText, hasAdv,
                "Action bindings, hold/toggle, deadzone/curve overrides, and input catalog.",
                () => data.OpenActionModal(id));
        }
    }

    private void BuildPadChips(EntMut row, InputActionDefinition def, bool allowAnalog)
    {
        var id = def.Id;
        var count = 0;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            var b = def.Bindings[i];

            if (!b.IsGamepad)
                continue;

            var slot = i;
            count++;
            widgets.AddPadGlyphChip(row, b, FormatPadChipLabel(b),
                () => data.BeginRebind(id, slot, allowAnalog),
                () => data.OpenBindingModal(id, slot));
        }

        if (count == 0)
        {
            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((76f, 28f))
                .AlignmentV(Alignment.Vertical)
                .FontV(style.Fonts.Mono)
                .FontSizeV(12)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.DimLogGold)
                .TextV("Unbound");
        }
    }

    private void BuildBottomBar(EntMut root)
    {
        Node(root, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddBarBtn(bar, "< PREV", 96f, 0, false, () => data.StepPadPage(-1));
            Node(bar)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((112f, 38f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextF(() => $"PAGE {data.PadPageIndex + 1} / {data.PadPageCount}");
            AddBarBtn(bar, "NEXT >", 96f, 1, false, () => data.StepPadPage(1));

            Node(bar).SizeRelativeV((0f, 1f)).SizeWeightV(1f);

            AddBarBtn(bar, "SWAP STICKS (LS / RS)", 236f, 2, false, data.SwapControllerSticks);
            AddBarBtn(bar, "RESET CONTROLLER DEFAULTS", 258f, 3, true,
                () => data.Modals.RequestReset(AppModernControlsResetKind.ControllerBindings));
        }
    }

    private void AddBarBtn(EntMut bar, string label, float width, int stagger, bool danger, Action onClick)
    {
        Node(bar, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, 38f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, danger);
        btn.Mutate().FontSizeV(14);
    }

    private string FormatPadChipLabel(InputBinding binding)
    {
        if (binding.Equals(InputBinding.Stick(GamepadStick.Left))) return "LS";
        if (binding.Equals(InputBinding.Stick(GamepadStick.Right))) return "RS";
        if (binding.Equals(InputBinding.DPad())) return "D-Pad";
        return data.Menu.Prompts.FormatBinding(binding);
    }

    private static int FindFirstPadSlot(InputActionDefinition def)
    {
        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad)
                return i;
        }

        return -1;
    }
}
