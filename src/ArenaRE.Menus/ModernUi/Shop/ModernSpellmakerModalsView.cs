namespace ArenaRE;

/// <summary>
/// Builds the ornate teal-and-gold filigree sub-modals for <see cref="ModernSpellmakerView"/>:
/// Effects action menu / scrollable pickers, interactive Effect Parameter Form, and inscription notice.
/// </summary>
[App]
public class ModernSpellmakerModalsView(ArenaRetroStyle style, ModernSpellmakerData data)
{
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
                    .TextF(() => data.PickerTitle);

                Node(box, out var list)
                    .SizeRelativeV((1f, 0f))
                    .SizeInnerSumRelativeV((0f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(5f);
                {
                    for (var i = 0; i < ModernSpellmakerData.MaxPickerRows; i++)
                    {
                        var slot = i;
                        Node(list, out var row)
                            .IsDisabledF(() => slot >= data.PickerRowCount)
                            .SizeRelativeV((1f, 0f))
                            .SizeV((0f, 38f))
                            .TextPaddingV((14f, 0f, 14f, 0f))
                            .TextF(() => data.GetPickerLabel(slot))
                            .OnClickF(() => data.ActivatePickerSlot(slot));
                        style.MarbleRow(row, slot, () => data.SelectedPickerSlot == slot);
                    }
                }

                Node(box, out var bar)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 40f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(10f);
                {
                    AddStoneModalBtn(bar, "CANCEL [Esc]", 2, false, data.CancelSubOverlay);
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
                    .TextV("DONE [Enter]")
                    .OnClickF(() => data.InvokeAction(7));
                style.StoneButton(done, 0, () => true, isDanger: false);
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
                Node(box)
                    .SizeRelativeV((1f, 0f))
                    .SizeTextRelativeV((0f, 1f))
                    .TextWrapV(true)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(20)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.ClassicYellow)
                    .TextShadowOffsetV((2f, 2f))
                    .TextShadowColorV(ArenaRetroPalette.Black)
                    .TextF(() => data.MessageBoxText);

                Node(box, out var ok)
                    .AlignmentV(Alignment.Horizontal)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((220f, 42f))
                    .TextV("CONTINUE [Enter]")
                    .OnClickF(() => data.InvokeAction(8));
                style.StoneButton(ok, 0, () => true, isDanger: false);
            }
        }
    }

    private void AddStoneModalBtn(EntMut bar, string label, int variant, bool primary, Action onClick)
    {
        Node(bar, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, variant, () => primary, isDanger: false);
        btn.Mutate().FontSizeV(15);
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
