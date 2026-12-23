namespace ArenaRE;

/// <summary>
/// Builds the ornate teal-and-gold filigree sub-modals for <see cref="ModernSpellmakerView"/>:
/// Effects action menu / scrollable pickers, interactive Effect Parameter Form, and inscription notice.
/// </summary>
[App]
public class ModernSpellmakerModalsView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ArenaRetroScrollText scrollText,
    ModernSpellmakerData data)
{
    private const float PickerRowHeight = 38f;
    private const float PickerRowSpacing = 5f;

    private readonly ModernTextScroll noticeScroll = new();
    /// <summary>Mounts the Picker/Action Menu, Effect Parameter Form, and Notice overlays under <paramref name="root"/>.</summary>
    public void BuildAll(EntMut root)
    {
        BuildPickerModal(root);
        BuildEffectFormModal(root);
        BuildNoticeModal(root);
    }

    private void BuildPickerModal(EntMut root)
    {
        Node(root, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => data.SubOverlay is not (SpellmakerSubOverlayKind.EffectsActionMenu or SpellmakerSubOverlayKind.PickerList))
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((460f, 0f))
                .SizeInnerSumRelativeV((0f, 1f))
                .PaddingV((26f, 22f, 26f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(10f)
                .IsScrollableF(() => data.CanScrollPicker)
                .OnScrollF(w => data.ScrollPickerWheel(w.Y));
            style.OrnateMarbleWindow(box, tealVariant: true);
            {
                Node(box, out var headRow)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 28f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight);
                {
                    Node(headRow)
                        .SizeRelativeV((0f, 1f))
                        .SizeWeightV(1f)
                        .FontV(style.Fonts.Heading)
                        .FontSizeV(20)
                        .TextAlignmentV(Alignment.Center)
                        .TextColorV(ArenaRetroPalette.BrightGold)
                        .TextF(() => data.PickerTitle);

                    Node(headRow)
                        .IsDisabledF(() => !data.CanScrollPicker)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .SizeRelativeV(Vec2.Zero)
                        .SizeTextRelativeV((1f, 0f))
                        .SizeV((0f, 28f))
                        .FontV(style.Fonts.Glyph)
                        .FontSizeV(13)
                        .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                        .TextColorV(ArenaRetroPalette.MutedGold)
                        .TextF(() => data.PickerRangeLabel);
                }

                Node(box, out var listRow)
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
                        for (var i = 0; i < ModernSpellmakerData.MaxPickerRows; i++)
                        {
                            var slot = i;
                            Node(list, out var row)
                                .IsDisabledF(() => slot >= data.PickerRowCount)
                                .SizeRelativeV((1f, 0f))
                                .SizeV((0f, PickerRowHeight))
                                .TextPaddingV((14f, 0f, 14f, 0f))
                                .TextF(() => data.GetPickerLabel(slot))
                                .TooltipF(() => data.GetPickerLabel(slot))
                                .OnClickF(() => data.ActivatePickerSlot(slot));
                            style.MarbleRow(row, slot, () => data.SelectedPickerSlot == slot);
                        }
                    }

                    scrollbar.AddVertical(listRow, ArenaRetroScrollbar.BindList(
                        () => data.PickerListScroll, data.ScrollPicker, data.SetPickerScrollFraction), false);
                }

                Node(box, out var bar)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 40f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(10f);
                {
                    AddStoneModalBtn(bar, () => data.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]", 2, false, data.CancelSubOverlay);
                    AddPickerScrollBtn(bar, "< PREV", 0, -4);
                    AddPickerScrollBtn(bar, "NEXT >", 1, 4);
                }
            }
        }
    }

    private void BuildEffectFormModal(EntMut root)
    {
        Node(root, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => data.SubOverlay != SpellmakerSubOverlayKind.EffectForm)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((560f, 0f))
                .SizeInnerSumRelativeV((0f, 1f))
                .PaddingV((26f, 22f, 26f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(10f);
            style.OrnateMarbleWindow(box, tealVariant: true);
            {
                Node(box)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 28f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(20)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextF(() => data.FormTitle);

                Node(box)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 22f))
                    .FontV(style.Fonts.Body)
                    .FontSizeV(16)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.FocusText)
                    .TextF(() => data.FormCostText);

                Node(box, out var rows)
                    .SizeRelativeV((1f, 0f))
                    .SizeInnerSumRelativeV((0f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(6f);
                {
                    for (var i = 0; i < ModernSpellmakerData.MaxFormControls; i++)
                        BuildFormControlRow(rows, i);
                }

                Node(box, out var done)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 44f))
                    .TextF(() => data.IsGamepadActive ? "DONE (A)" : "DONE [Enter]")
                    .OnClickF(() => data.InvokeAction(7));
                style.StoneButton(done, 0, () => false, isDanger: false);
            }
        }
    }

    private void BuildFormControlRow(EntMut parent, int index)
    {
        Node(parent, out var row)
            .IsDisabledF(() => index >= data.FormControlCount)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .PaddingV((12f, 0f, 8f, 0f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        style.MarbleRow(row, index, () => data.SelectedFormControl == index);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextF(() => data.GetFormLabel(index));

            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((86f, 36f))
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.GetFormValue(index));

            AddFormStepBtn(row, "-", index, -1, 0);
            AddFormStepBtn(row, "+", index, 1, 1);
        }
    }

    private void BuildNoticeModal(EntMut root)
    {
        Node(root, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => data.SubOverlay != SpellmakerSubOverlayKind.MessageBox)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((620f, 0f))
                .SizeInnerSumRelativeV((0f, 1f))
                .PaddingV((24f, 20f, 24f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(14f);
            style.OrnateMarbleWindow(box, tealVariant: true);
            {
                scrollText.Add(box, noticeScroll, new(
                    () => data.MessageBoxText,
                    style.Fonts.Body,
                    20,
                    () => ArenaRetroPalette.ClassicYellow,
                    () => Alignment.Center,
                    false,
                    true,
                    360f));

                Node(box, out var ok)
                    .AlignmentV(Alignment.Horizontal)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((220f, 42f))
                    .TextF(() => data.IsGamepadActive ? "CONTINUE (A)" : "CONTINUE [Enter]")
                    .OnClickF(() => data.InvokeAction(8));
                style.StoneButton(ok, 0, () => true, isDanger: false);
            }
        }
    }

    private void AddStoneModalBtn(EntMut bar, Func<string> label, int variant, bool primary, Action onClick)
    {
        Node(bar, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextF(() => label())
            .OnClickF(onClick);
        style.StoneButton(btn, variant, () => primary, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }

    private float ComputePickerHeight()
    {
        var count = Math.Max(1, data.PickerRowCount);
        return count * PickerRowHeight + (count - 1) * PickerRowSpacing;
    }

    private void AddPickerScrollBtn(EntMut bar, string label, int variant, int delta)
    {
        Node(bar, out var btn)
            .IsDisabledF(() => !data.CanScrollPicker)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((104f, 40f))
            .TextV(label)
            .OnClickF(() => data.ScrollPicker(delta));
        style.StoneButton(btn, variant, () => false, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }

    private void AddFormStepBtn(EntMut row, string label, int index, int dir, int variant)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .AlignmentV(Alignment.Vertical)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((38f, 28f))
            .TextV(label)
            .OnClickF(() => data.StepFormControl(index, dir));
        style.StoneButton(btn, variant, () => false, isDanger: false);
        btn.Mutate().FontSizeV(16);
    }
}
