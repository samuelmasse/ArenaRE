namespace ArenaRE;

/// <summary>
/// Retro-2D Independent Controls rebinding screen matching the approved v3 design:
/// separate <c>MODERN CONTROLS | CLASSIC CONTROLS</c> and <c>KEYBOARD &amp; MOUSE | CONTROLLER</c> tabs,
/// 2-column couch-readable binding table, live press-to-bind capture modal, and conflict resolution.
/// </summary>
[App]
public class ModernControlsView(ArenaRetroStyle style, ModernControlsData data)
{
    /// <summary>Refreshes bindings, advances press-to-bind capture, and optionally polls navigation.</summary>
    public void Update(bool pollInput = true) => data.Update(pollInput);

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
                .SizeV((1120f, 624f))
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

            BuildCaptureModal(dim);
            BuildConflictModal(dim);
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
                .TextV("BACK [Esc]")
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
            .InnerSpacingV(14f);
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
            .CursorF(() => CursorShape.Hand)
            .PaddingV((12f, 6f, 10f, 6f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f)
            .OnClickF(() => data.BeginRebindSlot(slot));
        style.GoldFramedBox(row, () => data.SelectedSlot == slot || row.IsHoveredR);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextF(() => data.GetRowName(slot));

            Node(row, out var pill)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((148f, 30f))
                .AlignmentV(Alignment.Vertical)
                .ColorV(ArenaRetroPalette.RecessedBlack)
                .FontV(style.Fonts.Mono)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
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
                .OnClickF(data.ResetActiveSchemeDefaults);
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

    private void BuildCaptureModal(EntMut dim)
    {
        Node(dim, out var over)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.IsCapturing)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(over, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((520f, 210f))
                .PaddingV((24f, 20f, 24f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.GranitePanel(box, addRivets: true);
            {
                Node(box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 30f))
                    .FontV(style.Fonts.Heading).FontSizeV(20).TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold).TextF(() => data.CaptureTitle);
                Node(box).SizeRelativeV((1f, 0f)).SizeWeightV(1f).FontV(style.Fonts.Body).FontSizeV(20)
                    .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.FocusText).TextF(() => data.CapturePrompt);
                Node(box, out var cancel).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 42f))
                    .TextV("CANCEL [Esc]").OnClickF(data.CancelRebind);
                style.StoneButton(cancel, 0, () => false, isDanger: false);
            }
        }
    }

    private void BuildConflictModal(EntMut dim)
    {
        Node(dim, out var over)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.HasConflict)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(over, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((576f, 264f))
                .PaddingV((28f, 24f, 28f, 22f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.OrnateMarbleWindow(box, tealVariant: false);
            {
                Node(box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 28f))
                    .FontV(style.Fonts.Heading).FontSizeV(20).TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold).TextV("BINDING CONFLICT");
                Node(box).SizeRelativeV((1f, 0f)).SizeWeightV(1f).TextWrapV(true).FontV(style.Fonts.Body).FontSizeV(18)
                    .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.FocusText).TextF(() => data.ConflictBody);
                Node(box, out var btns).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 42f))
                    .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(8f);
                {
                    AddConflictBtn(btns, "REPLACE", 0, true);
                    AddConflictBtn(btns, "SWAP", 1, false);
                    AddConflictBtn(btns, "KEEP BOTH", 2, false);
                    AddConflictBtn(btns, "CANCEL", 3, false);
                }
            }
        }
    }

    private void AddConflictBtn(EntMut row, string label, int option, bool primary)
    {
        Node(row, out var btn).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextV(label).OnClickF(() => data.ResolveConflict(option));
        style.StoneButton(btn, option, () => primary, isDanger: false);
        btn.Mutate().FontSizeV(14);
    }
}
