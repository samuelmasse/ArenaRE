namespace ArenaRE;

/// <summary>
/// Compact retro-2D Modern gameplay modal overlays (Spell Picker, Use Item Picker, Loot Window with Take All,
/// MessageBox notices, Dungeon Riddle prompts, Palace Main-Quest prompts, and Death Screen) layered cleanly
/// over the persistent Modern HUD without blinking or blocking the live 3D view unnecessarily.
/// </summary>
[App]
public class ModernPlayModalsView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ArenaRetroScrollText scrollText,
    ModernPlayModalsData data)
{
    private const float PickerRowHeight = 38f;
    private const float PickerRowSpacing = 5f;

    private readonly ModernTextScroll noticeScroll = new();
    private readonly ModernTextScroll dialogScroll = new();

    /// <summary>Refreshes gameplay modal snapshot and processes Modern controls.</summary>
    public void Update(LevelPlayState play) => data.Update(play, true);

    /// <summary>Refreshes gameplay modal snapshot and optionally processes Modern controls.</summary>
    public void Update(LevelPlayState play, bool pollInput) => data.Update(play, pollInput);

    /// <summary>Clears cached references on unmount.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern gameplay modal overlay root under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var layer)
            .IsFloatingV(true)
            .SizeRelativeV((1f, 1f))
            .ColorF(() => data.Modal is ActivePlayModal.DeathScreen or ActivePlayModal.MainQuestPrompt
                ? ArenaRetroPalette.ModalDim
                : Vec4.Zero);
        {
            BuildPickerCard(layer);
            BuildCompactNoticeCard(layer);
            BuildDialogCard(layer);
        }

        return layer;
    }

    private void BuildPickerCard(EntMut layer)
    {
        Node(layer, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.IsPickerLayout)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((480f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((22f, 16f, 22f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(10f)
            .IsScrollableF(() => data.CanScroll)
            .OnScrollF(w => data.ScrollByWheel(w.Y));
        style.MarbleSlab(card);
        {
            Node(card, out var headRow)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight);
            {
                Node(headRow)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(21)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextShadowOffsetV((2f, 2f))
                    .TextShadowColorV(ArenaRetroPalette.Black)
                    .TextF(() => data.Title);

                Node(headRow)
                    .IsDisabledF(() => !data.CanScroll)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeTextRelativeV((1f, 0f))
                    .SizeV((0f, 28f))
                    .FontV(style.Fonts.Glyph)
                    .FontSizeV(13)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.MutedGold)
                    .TextF(() => data.RangeLabel);
            }

            Node(card, out var listRow)
                .SizeRelativeV((1f, 0f))
                .SizeF(() => (0f, ComputePickerHeight()))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                Node(listRow, out var list)
                    .SizeRelativeV((1f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(PickerRowSpacing);
                {
                    Node(list)
                        .IsDisabledF(() => data.VisibleRowCount > 0)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, 34f))
                        .FontV(style.Fonts.Body)
                        .FontSizeV(19)
                        .TextAlignmentV(Alignment.Center)
                        .TextColorV(ArenaRetroPalette.MutedGold)
                        .TextV("Nothing available.");

                    for (var i = 0; i < ModernPlayModalsData.MaxVisibleRows; i++)
                    {
                        var slot = i;
                        Node(list, out var row)
                            .IsDisabledF(() => slot >= data.VisibleRowCount)
                            .SizeRelativeV((1f, 0f))
                            .SizeV((0f, PickerRowHeight))
                            .TextPaddingV((14f, 0f, 14f, 0f))
                            .TextF(() => data.GetRowLabel(slot))
                            .TooltipF(() => data.GetRowLabel(slot))
                            .OnClickF(() => data.ActivatePickerRow(slot));
                        style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
                    }
                }

                scrollbar.AddVertical(listRow, ArenaRetroScrollbar.BindList(
                    () => data.ListScroll, data.ScrollBy, data.SetScrollFraction), false);
            }

            Node(card, out var btns)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 40f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                Node(btns, out var takeAll)
                    .IsDisabledF(() => data.Modal != ActivePlayModal.LootWindow)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "TAKE ALL (X)" : "TAKE ALL [X]")
                    .OnClickF(data.TakeAllLoot);
                style.StoneButton(takeAll, 0, () => false, isDanger: false);
                takeAll.Mutate().FontSizeV(17);

                Node(btns, out var close)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]")
                    .OnClickF(data.ClosePicker);
                style.StoneButton(close, 1, () => false, isDanger: false);
                close.Mutate().FontSizeV(17);
            }
        }
    }

    private void BuildCompactNoticeCard(EntMut layer)
    {
        Node(layer, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Modal is not (ActivePlayModal.MessageBox or ActivePlayModal.DeathScreen))
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => (data.NoticeCardWidth, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((26f, 18f, 26f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(14f)
            .OnClickF(() => data.ResolveDialog(true));
        style.MarbleSlab(card);
        {
            scrollText.Add(card, noticeScroll, new(
                () => data.BodyText,
                style.Fonts.Body,
                21,
                () => ArenaRetroPalette.ClassicYellow,
                () => data.NoticeAlignment,
                false,
                true,
                420f));

            Node(card, out var ok)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((176f, 36f))
                .TextF(() => data.PrimaryBtn)
                .OnClickF(() => data.ResolveDialog(true));
            style.StoneButton(ok, 0, () => true, isDanger: false);
            ok.Mutate().FontSizeV(16);
        }
    }

    private void BuildDialogCard(EntMut layer)
    {
        Node(layer, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => data.IsPickerLayout || data.Modal is ActivePlayModal.MessageBox or ActivePlayModal.DeathScreen)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => (data.DialogCardWidth, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((26f, 18f, 26f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(14f);
        style.MarbleSlab(card);
        {
            Node(card)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(21)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.Title);

            scrollText.Add(card, dialogScroll, new(
                () => data.BodyText,
                style.Fonts.Body,
                21,
                () => ArenaRetroPalette.ClassicYellow,
                () => data.DialogAlignment,
                false,
                true,
                380f));

            Node(card, out var riddleBox)
                .IsDisabledF(() => data.Modal != ActivePlayModal.RiddlePrompt)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextPaddingV((14f, 0f, 14f, 0f))
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.RiddleAnswer);
            style.GoldFramedBox(riddleBox, () => true);

            Node(card, out var btns)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 42f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(12f);
            {
                Node(btns, out var primary)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.PrimaryBtn)
                    .OnClickF(() => data.ResolveDialog(true));
                style.StoneButton(primary, 0, () => true, isDanger: false);

                Node(btns, out var secondary)
                    .IsDisabledF(() => data.SecondaryBtn.Length == 0)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.SecondaryBtn)
                    .OnClickF(() => data.ResolveDialog(false));
                style.StoneButton(secondary, 1, () => false, isDanger: false);
            }
        }
    }

    private float ComputePickerHeight()
    {
        var count = Math.Max(1, data.VisibleRowCount);
        return count * PickerRowHeight + (count - 1) * PickerRowSpacing;
    }
}
