namespace ArenaRE;

/// <summary>
/// Retro-2D Independent Controls rebinding screen matching the approved v3 design:
/// separate <c>MODERN CONTROLS | CLASSIC CONTROLS</c> and <c>KEYBOARD &amp; MOUSE | CONTROLLER</c> tabs,
/// 2-column couch-readable binding table, live press-to-bind capture modal, and conflict resolution.
/// </summary>
[App]
public class ModernControlsView(
    ArenaRetroStyle style,
    ModernControlsData data,
    ModernControlsModalsView modals)
{
    /// <summary>Refreshes bindings, advances press-to-bind capture, and polls navigation.</summary>
    public void Update() => data.Update(true);

    /// <summary>Refreshes bindings, advances press-to-bind capture, and optionally polls navigation.</summary>
    public void Update(bool pollInput) => data.Update(pollInput);

    /// <summary>Cancels any active capture and clears transient view state.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern Controls screen root under <paramref name="parent"/>.</summary>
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
                .SizeF(() => ModernResponsiveLayout.FitSize(dim, 1120f, 624f, 32f, 32f))
                .PaddingV((24f, 18f, 24f, 16f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.GranitePanel(panel, addRivets: true);
            {
                BuildSchemeTabsHeader(panel);
                BuildDeviceAndBannerRow(panel);
                BuildTwoColumnGrid(panel);
                BuildBottomActionRow(panel);
                BuildFooterBar(panel);
            }

            modals.BuildAll(dim);
        }

        return dim;
    }

    private void BuildSchemeTabsHeader(EntMut panel)
    {
        Node(panel, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddSchemeTab(bar, "MODERN CONTROLS", isModern: true, 0);
            AddSchemeTab(bar, "CLASSIC CONTROLS", isModern: false, 1);
            Node(bar).SizeRelativeV((0f, 1f)).SizeWeightV(1f);

            Node(bar, out var back)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((142f, 42f))
                .TextF(() => data.IsGamepadActive ? "BACK (B)" : "BACK [Esc]")
                .OnClickF(data.Close);
            style.StoneButton(back, 3, () => false, isDanger: false);
            back.Mutate().FontSizeV(16);
        }
    }

    private void AddSchemeTab(EntMut bar, string label, bool isModern, int stagger)
    {
        Node(bar, out var tab)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((226f, 42f))
            .TextV(label)
            .OnClickF(() => data.SetScheme(isModern));
        style.RetroTab(tab, stagger, () => data.IsModernScheme == isModern);
    }

    private void BuildDeviceAndBannerRow(EntMut panel)
    {
        Node(panel, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddDeviceTab(row, "KEYBOARD & MOUSE", isController: false, 0);
            AddDeviceTab(row, "CONTROLLER", isController: true, 1);

            Node(row, out var banner)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .ColorV(ArenaRetroPalette.RecessedBlack)
                .FontV(style.Fonts.Body)
                .FontSizeV(15)
                .TextPaddingV((12f, 0f, 12f, 0f))
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV("Modern & Classic bindings are stored completely separately.");
            ArenaRetroStyle.AddSolidBorder(banner, ArenaRetroPalette.SlotGoldBorder, 1.5f);
        }
    }

    private void AddDeviceTab(EntMut row, string label, bool isController, int stagger)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((196f, 36f))
            .TextV(label)
            .OnClickF(() => data.SetDevice(isController));
        style.RetroTab(btn, stagger + 2, () => data.IsControllerDevice == isController);
        btn.Mutate().FontSizeV(15);
    }

    private void BuildTwoColumnGrid(EntMut panel)
    {
        Node(panel, out var cols)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(14f)
            .IsScrollableV(true)
            .OnScrollF(w => data.ScrollPageWheel(w.Y));
        {
            BuildBindingColumn(cols, 0);
            BuildBindingColumn(cols, ModernControlsData.RowsPerColumn);
        }
    }

    private void BuildBindingColumn(EntMut cols, int startSlot)
    {
        Node(cols, out var col)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((12f, 10f, 12f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(7f);
        style.MarbleSlab(col);
        {
            for (var r = 0; r < ModernControlsData.RowsPerColumn; r++)
                BuildBindingRow(col, startSlot + r);
        }
    }

    private void BuildBindingRow(EntMut col, int slot)
    {
        Node(col, out var row)
            .IsDisabledF(() => slot >= data.VisibleCount)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .IsSelectableV(true)
            .CursorF(() => data.IsRowRebindable(slot) ? CursorShape.Hand : CursorShape.Default)
            .PaddingV((12f, 6f, 10f, 6f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f)
            .TooltipF(() => data.GetRowTooltip(slot))
            .OnClickF(() => data.BeginRebindSlot(slot));
        style.GoldFramedBox(row, () => style.IsHighlighted(row, () => data.SelectedSlot == slot));
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => data.IsRowRebindable(slot) ? ArenaRetroPalette.FocusText : ArenaRetroPalette.MutedGold)
                .TextF(() => data.GetRowName(slot));

            Node(row, out var pill)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((216f, 30f))
                .AlignmentV(Alignment.Vertical)
                .ColorV(ArenaRetroPalette.RecessedBlack)
                .FontV(style.Fonts.Mono)
                .FontSizeF(() => data.GetRowBinding(slot).Length > 20 ? 11 : 13)
                .TextAlignmentV(Alignment.Center)
                .TextColorF(() => data.IsRowRebindable(slot) ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.DimLogGold)
                .TextF(() => data.GetRowBinding(slot));
            ArenaRetroStyle.AddSolidBorder(pill, ArenaRetroPalette.SlotGoldBorder, 1.5f);
        }
    }

    private void BuildBottomActionRow(EntMut panel)
    {
        Node(panel, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 40f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddSmallBtn(row, "< PREV", 104f, 0, () => data.StepPage(-1));
            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((116f, 38f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextF(() => data.PageLabel);
            AddSmallBtn(row, "NEXT >", 104f, 1, () => data.StepPage(1));

            Node(row).SizeRelativeV((0f, 1f)).SizeWeightV(1f);

            Node(row, out var resetBtn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((280f, 38f))
                .TextF(() => data.IsModernScheme ? "RESET MODERN DEFAULTS" : "RESET CLASSIC DEFAULTS")
                .OnClickF(data.RequestResetDefaults);
            style.StoneButton(resetBtn, 4, () => false, isDanger: true);
            resetBtn.Mutate().FontSizeV(15);
        }
    }

    private void AddSmallBtn(EntMut row, string label, float width, int stagger, Action onClick)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, 38f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }

    private void BuildFooterBar(EntMut panel)
    {
        Node(panel, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .PaddingV((12f, 4f, 12f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        style.GranitePanel(footer, addRivets: false);
        {
            Node(footer, out var kbm)
                .IsDisabledF(() => data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddKeycapPrompt(kbm, "Q / E", "Modern / Classic");
                style.AddKeycapPrompt(kbm, "[ / ]", "KBM / Controller");
                style.AddKeycapPrompt(kbm, "Click / Enter", "Rebind");
                style.AddKeycapPrompt(kbm, "Esc", "Back");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddGamepadPrompt(pad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Modern/Classic");
                style.AddGamepadPrompt(pad, "LT/RT", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "KBM/Pad");
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Rebind");
                style.AddGamepadPrompt(pad, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Next Page");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back");
            }
        }
    }
}
