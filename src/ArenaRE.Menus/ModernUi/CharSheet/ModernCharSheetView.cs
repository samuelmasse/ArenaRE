namespace ArenaRE;

/// <summary>
/// Full-screen retro-2D 3-column Modern Character Sheet:
/// left seamless teal marble stats, center live paperdoll with +AC numbers,
/// right coarse dungeon stone Equipment / Spells / Quests list and actions.
/// </summary>
[App]
public class ModernCharSheetView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ArenaRetroScrollText scrollText,
    ModernCharSheetData data,
    ModernCharSheetStatsView statsView)
{
    private readonly ModernTextScroll questScroll = new();
    private readonly ModernTextScroll modalScroll = new();

    /// <summary>Refreshes character sheet data and processes Modern KBM/Controller controls.</summary>
    public void Update(CharSheetState sheet) => data.Update(sheet, true);

    /// <summary>Refreshes character sheet data and optionally processes Modern KBM/Controller controls.</summary>
    public void Update(CharSheetState sheet, bool pollInput) => data.Update(sheet, pollInput);

    /// <summary>Clears cached character sheet state when closing.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the 3-column Character Sheet root under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .ColorV(new(0.03f, 0.03f, 0.04f, 1f))
            .PaddingV((24f, 20f, 24f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        {
            Node(root, out var columns)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(14f);
            {
                statsView.BuildLeftStatsColumn(columns);
                statsView.BuildCenterPaperdoll(columns);
                BuildRightEquipmentColumn(columns);
            }

            BuildFooterBar(root);
            BuildModalOverlay(root);
        }

        return root;
    }

    private void BuildRightEquipmentColumn(EntMut columns)
    {
        Node(columns, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((16f, 14f, 16f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        style.InvStonePanel(right);
        {
            BuildTabRow(right);
            BuildItemList(right);
            BuildDetailAndActions(right);
        }
    }

    private void BuildTabRow(EntMut right)
    {
        Node(right, out var tabs)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 40f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        {
            AddTab(tabs, "EQUIPMENT", ModernCharSheetTab.Equipment, 0);
            AddTab(tabs, "SPELLS", ModernCharSheetTab.Spells, 1);
            AddTab(tabs, "QUESTS", ModernCharSheetTab.Quests, 2);
        }
    }

    private void AddTab(EntMut tabs, string label, ModernCharSheetTab tab, int stagger)
    {
        Node(tabs, out var btn)
            .IsDisabledF(() => tab == ModernCharSheetTab.Spells && !data.CanCastSpells)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextV(label)
            .OnClickF(() => data.SetTab(tab));
        style.RetroTab(btn, stagger, () => data.ActiveTab == tab);
    }

    private void BuildItemList(EntMut right)
    {
        Node(right, out var listBox)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .PaddingV((8f, 8f, 8f, 8f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(6f)
            .IsScrollableF(() => data.CanScroll)
            .OnScrollF(w => data.ScrollByWheel(w.Y));
        ArenaRetroStyle.AddSolidBorder(listBox, ArenaRetroPalette.SlotGoldBorder, 2f);
        {
            Node(listBox, out var questBox)
                .IsDisabledF(() => data.ActiveTab != ModernCharSheetTab.Quests || data.QuestSummary.Length == 0)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeInnerSumRelativeV((0f, 1f))
                .PaddingV((6f, 4f, 6f, 4f));
            scrollText.Add(questBox, questScroll, new(
                () => data.QuestSummary,
                style.Fonts.Body,
                17,
                () => ArenaRetroPalette.FocusText,
                () => Alignment.Left | Alignment.Top,
                false,
                true,
                160f));

            Node(listBox, out var rowsArea)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(6f);
            {
                Node(rowsArea, out var rowsCol)
                    .SizeRelativeV((1f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(4f);
                {
                    Node(rowsCol)
                        .IsDisabledF(() => data.VisibleRowCount > 0 || data.ActiveTab == ModernCharSheetTab.Quests)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, 34f))
                        .FontV(style.Fonts.Body)
                        .FontSizeV(18)
                        .TextPaddingV((8f, 0f, 8f, 0f))
                        .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                        .TextColorV(ArenaRetroPalette.MutedGold)
                        .TextV("Empty.");

                    for (var i = 0; i < ModernCharSheetData.MaxVisibleRows; i++)
                        BuildItemRow(rowsCol, i);
                }

                scrollbar.AddVertical(rowsArea, ArenaRetroScrollbar.BindList(
                    () => data.ListScroll, data.ScrollBy, data.SetScrollFraction), false);
            }

            Node(listBox)
                .IsDisabledF(() => !data.CanScroll)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 18f))
                .FontV(style.Fonts.Glyph)
                .FontSizeV(12)
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => data.RangeLabel);
        }
    }

    private void BuildItemRow(EntMut listBox, int slot)
    {
        Node(listBox, out var row)
            .IsDisabledF(() => slot >= data.VisibleRowCount)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .TextPaddingV((12f, 0f, 10f, 0f))
            .TextF(() => data.GetRowLabel(slot))
            .TooltipF(() => data.GetRowLabel(slot))
            .OnClickF(() => data.ActivateSlot(slot));
        style.StoneButton(row, slot, () => data.SelectedSlot == slot, isDanger: false);
        row.Mutate()
            .FontV(style.Fonts.Body)
            .FontSizeV(18)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorF(() => ResolveRowColor(row, slot));
    }

    private Vec4 ResolveRowColor(EntMut row, int slot)
    {
        if (style.IsHighlighted(row, () => data.SelectedSlot == slot))
            return ArenaRetroPalette.FocusText;

        if (data.IsRowEquipped(slot))
            return ArenaRetroPalette.BrightGold;

        return data.IsRowMagic(slot) ? ArenaRetroPalette.MagicBlue : ArenaRetroPalette.GoldText;
    }

    private void BuildDetailAndActions(EntMut right)
    {
        Node(right, out var infoBox)
            .SizeWeightTypeV(SizeWeightType.Self)
            .IsDisabledF(() => data.FeedbackText.Length == 0)
            .SizeRelativeV((1f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((10f, 6f, 10f, 6f));
        style.MarbleSlab(infoBox);
        {
            Node(infoBox)
                .SizeRelativeV((1f, 0f))
                .SizeTextRelativeV((0f, 1f))
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextF(() => data.FeedbackText);
        }

        Node(right, out var btnRow)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 42f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        {
            AddActionButton(
                btnRow,
                () => data.ActiveTab == ModernCharSheetTab.Spells ? "SELECT" : (data.IsSelectedEquipped ? "UNEQUIP" : "EQUIP"),
                0,
                () => data.ActivateSlot(data.SelectedSlot),
                () => data.ActiveTab != ModernCharSheetTab.Quests && data.VisibleRowCount > 0,
                false);
            AddActionButton(btnRow, () => "USE", 1, data.UseSelected,
                () => data.ActiveTab == ModernCharSheetTab.Equipment && data.VisibleRowCount > 0, false);
            AddActionButton(btnRow, () => "INSPECT", 2, data.InspectSelected,
                () => data.ActiveTab != ModernCharSheetTab.Quests && data.VisibleRowCount > 0, false);
            AddActionButton(btnRow, () => "DROP", 3, data.DropSelected,
                () => data.ActiveTab == ModernCharSheetTab.Equipment && data.VisibleRowCount > 0, true);
            AddActionButton(btnRow, () => "CLOSE", 4, data.Close, () => true, false);
        }
    }

    private void AddActionButton(EntMut row, Func<string> label, int stagger, Action onClick, Func<bool> visible, bool danger)
    {
        Node(row, out var btn)
            .IsDisabledF(() => !visible())
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextF(() => label())
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: danger);
        btn.Mutate().FontSizeV(15);
    }

    private void BuildFooterBar(EntMut root)
    {
        Node(root, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 36f))
            .PaddingV((14f, 5f, 14f, 5f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        style.GranitePanel(footer, addRivets: false);

        Node(footer, out var kbm)
            .IsDisabledF(() => data.IsGamepadActive).SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        style.AddKeycapPrompt(kbm, "Q / E", "Tabs");
        style.AddKeycapPrompt(kbm, "Enter", "Equip / Select");
        style.AddKeycapPrompt(kbm, "X / Y", "Use / Drop");
        style.AddKeycapPrompt(kbm, "F", "Inspect");
        style.AddKeycapPrompt(kbm, "Tab / Esc", "Close");

        Node(footer, out var pad)
            .IsDisabledF(() => !data.IsGamepadActive).SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        style.AddGamepadPrompt(pad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Tabs");
        style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Equip");
        style.AddGamepadPrompt(pad, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Use");
        style.AddGamepadPrompt(pad, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Drop");
        style.AddGamepadPrompt(pad, "R3", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Inspect");
        style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Close");
    }

    private void BuildModalOverlay(EntMut root)
    {
        Node(root, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.HasModal)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitSize(dim, 540f, 260f, 36f, 36f))
                .PaddingV((24f, 20f, 24f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.MarbleSlab(box);
            {
                Node(box, out var modalTextWrap).SizeRelativeV((1f, 0f)).SizeWeightV(1f);
                scrollText.Add(modalTextWrap, modalScroll, new(
                    () => data.ModalText,
                    style.Fonts.Body,
                    19,
                    () => ArenaRetroPalette.FocusText,
                    () => Alignment.Center,
                    false,
                    true,
                    0f));

                Node(box, out var btns)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 44f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(14f);
                {
                    Node(btns, out var yesBtn)
                        .IsDisabledF(() => !data.IsConfirmModal)
                        .SizeRelativeV((0f, 1f))
                        .SizeWeightV(1f)
                        .TextF(() => data.IsGamepadActive ? "YES (A)" : "YES [Enter]")
                        .OnClickF(() => data.ResolveModal(true));
                    style.StoneButton(yesBtn, 0, () => true, isDanger: true);

                    Node(btns, out var noBtn)
                        .SizeRelativeV((0f, 1f))
                        .SizeWeightV(1f)
                        .TextF(() => data.IsConfirmModal
                            ? (data.IsGamepadActive ? "NO (B)" : "NO [Esc]")
                            : (data.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]"))
                        .OnClickF(() => data.ResolveModal(false));
                    style.StoneButton(noBtn, 1, () => !data.IsConfirmModal, isDanger: false);
                }
            }
        }
    }
}
