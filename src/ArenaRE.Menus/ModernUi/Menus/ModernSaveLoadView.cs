namespace ArenaRE;

/// <summary>
/// Retro-2D Modern Save / Load screen: riveted granite frame, hammered-gold <c>SAVE GAME | LOAD GAME</c> tabs,
/// 5 large classic gold-bordered black save slots, detail/rename card, and adaptive KBM/Controller prompts.
/// </summary>
[App]
public class ModernSaveLoadView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ArenaRetroScrollText scrollText,
    ModernSaveLoadData data)
{
    private readonly ModernTextScroll detailScroll = new();
    private readonly ModernTextScroll noticeScroll = new();

    /// <summary>Refreshes save slot summaries and polls Modern controls.</summary>
    public void Update(LoadSaveState loadSave) => data.Update(loadSave, true);

    /// <summary>Refreshes save slot summaries and optionally polls Modern controls.</summary>
    public void Update(LoadSaveState loadSave, bool pollInput) => data.Update(loadSave, pollInput);

    /// <summary>Clears cached save/load references on exit.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern Save / Load screen under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var bg)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(bg, out var panel)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitSize(bg, 1040f, 596f, 32f, 32f))
                .PaddingV((24f, 20f, 24f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.GranitePanel(panel, addRivets: true);
            {
                BuildTopTabBar(panel);

                Node(panel, out var mid)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(18f);
                {
                    BuildSlotList(mid);
                    BuildSlotDetailPanel(mid);
                }

                BuildFooterBar(panel);
            }

            BuildNoticeOverlay(bg);
        }

        return bg;
    }

    private void BuildTopTabBar(EntMut panel)
    {
        Node(panel, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(bar, out var saveTab)
                .IsDisabledF(() => !data.CanSaveTab)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((176f, 42f))
                .TextV("SAVE GAME")
                .OnClickF(() => data.SwitchMode(LoadSaveMode.Save));
            style.RetroTab(saveTab, 0, () => data.IsSaveMode);

            Node(bar, out var loadTab)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((176f, 42f))
                .TextV("LOAD GAME")
                .OnClickF(() => data.SwitchMode(LoadSaveMode.Load));
            style.RetroTab(loadTab, 1, () => !data.IsSaveMode);

            Node(bar).SizeRelativeV((0f, 1f)).SizeWeightV(1f);

            Node(bar)
                .IsDisabledF(() => !data.CanScroll)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 42f))
                .FontV(style.Fonts.Glyph)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => data.RangeLabel);

            Node(bar, out var backBtn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((136f, 42f))
                .TextF(() => data.IsGamepadActive ? "BACK (B)" : "BACK [Esc]")
                .OnClickF(data.Exit);
            style.StoneButton(backBtn, 3, () => false, isDanger: false);
            backBtn.Mutate().FontSizeV(16);
        }
    }

    private void BuildSlotList(EntMut mid)
    {
        Node(mid, out var slotRow)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0.58f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f)
            .IsScrollableF(() => data.CanScroll)
            .OnScrollF(w => data.ScrollByWheel(w.Y));
        {
            Node(slotRow, out var list)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(10f);
            {
                for (var i = 0; i < ModernSaveLoadData.VisibleSlots; i++)
                    BuildSlotCard(list, i);
            }

            scrollbar.AddVertical(slotRow, ArenaRetroScrollbar.BindList(
                () => data.SlotScroll, data.ScrollBy, data.SetScrollFraction), false);
        }
    }

    private void BuildSlotCard(EntMut list, int row)
    {
        Node(list, out var card)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 78f))
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .PaddingV((16f, 10f, 16f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(4f)
            .TooltipF(() => data.GetSlotTitle(row))
            .OnClickF(() =>
            {
                if (data.SelectedRow == row)
                    data.ActivateSelected();
                else data.SelectRow(row);
            });
        style.GoldFramedBox(card, () => data.SelectedRow == row, () => !style.ShowFocusHighlight && card.IsHoveredR);
        {
            Node(card)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => data.IsSlotOccupied(row) ? ArenaRetroPalette.FocusText : ArenaRetroPalette.MutedGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.GetSlotTitle(row));

            Node(card)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 20f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.GoldText)
                .TextF(() => data.GetSlotSubtitle(row));
        }
    }

    private void BuildSlotDetailPanel(EntMut mid)
    {
        Node(mid, out var detail)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((20f, 18f, 20f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        style.MarbleSlab(detail);
        {
            Node(detail)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 30f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(22)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.SelectedHeader);

            Node(detail, out var editBox)
                .SizeWeightTypeV(SizeWeightType.Self)
                .IsDisabledF(() => !data.IsEditingLabel)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 52f))
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextPaddingV((12f, 0f, 12f, 0f))
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.EditDraft);
            style.GoldFramedBox(editBox, () => true);

            Node(detail, out var descWrap).SizeRelativeV((1f, 0f)).SizeWeightV(1f);
            scrollText.Add(descWrap, detailScroll, new(
                () => data.IsEditingLabel
                    ? (data.IsGamepadActive
                        ? "Use the on-screen keyboard to name this save, then press Start or Done."
                        : "Type a name for this saved game, then press Enter or click Save.")
                    : data.SelectedBody,
                style.Fonts.Body,
                19,
                () => ArenaRetroPalette.FocusText,
                () => Alignment.Left | Alignment.Top,
                false,
                true,
                0f));

            Node(detail, out var primaryBtn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 48f))
                .TextF(() => data.IsEditingLabel
                    ? (data.IsGamepadActive ? "CONFIRM SAVE (Start)" : "CONFIRM SAVE [Enter]")
                    : (data.IsSaveMode ? (data.IsSelectedOccupied ? "OVERWRITE SLOT" : "SAVE TO SLOT") : "LOAD SAVED GAME"))
                .OnClickF(() =>
                {
                    if (data.IsEditingLabel)
                        data.ResolveEdit(true);
                    else data.ActivateSelected();
                });
            style.StoneButton(primaryBtn, 0, () => data.IsEditingLabel, isDanger: false);

            Node(detail, out var cancelBtn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .IsDisabledF(() => !data.IsEditingLabel)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 42f))
                .TextF(() => data.IsGamepadActive ? "CANCEL EDIT (B)" : "CANCEL EDIT [Esc]")
                .OnClickF(() => data.ResolveEdit(false));
            style.StoneButton(cancelBtn, 1, () => false, isDanger: false);
        }
    }

    private void BuildFooterBar(EntMut panel)
    {
        Node(panel, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((14f, 5f, 14f, 5f))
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
                style.AddKeycapPrompt(kbm, "Q / E", "Save / Load Tab");
                style.AddKeycapPrompt(kbm, "Enter", "Confirm Slot");
                style.AddKeycapPrompt(kbm, "Esc", "Back");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddGamepadPrompt(pad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Save / Load");
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Confirm");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back");
            }
        }
    }

    private void BuildNoticeOverlay(EntMut bg)
    {
        Node(bg, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => data.NoticeText.Length == 0)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((520f, 236f))
                .PaddingV((28f, 24f, 28f, 22f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.OrnateMarbleWindow(box, tealVariant: false);
            {
                Node(box, out var noticeWrap).SizeRelativeV((1f, 0f)).SizeWeightV(1f);
                scrollText.Add(noticeWrap, noticeScroll, new(
                    () => data.NoticeText,
                    style.Fonts.Body,
                    20,
                    () => ArenaRetroPalette.FocusText,
                    () => Alignment.Center,
                    false,
                    true,
                    0f));

                Node(box, out var ok)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 44f))
                    .TextF(() => data.IsGamepadActive ? "CONTINUE (A)" : "CONTINUE [Enter]")
                    .OnClickF(data.DismissNotice);
                style.StoneButton(ok, 0, () => true, isDanger: false);
            }
        }
    }
}
