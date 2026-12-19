namespace ArenaRE;

/// <summary>
/// Retro-2D Modern gameplay modal overlays for Spell Picker, Use Item Picker, Loot Window (with Take All),
/// MessageBox notices, Dungeon Riddle prompts, Palace Main-Quest prompts, and Death Screen.
/// </summary>
[App]
public class ModernPlayModalsView(ArenaRetroStyle style, ModernPlayModalsData data)
{
    /// <summary>Refreshes gameplay modal snapshot and processes Modern controls.</summary>
    public void Update(LevelPlayState play) => data.Update(play);

    /// <summary>Clears cached references on unmount.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern gameplay modal root under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var dim)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            BuildPickerCard(dim);
            BuildDialogCard(dim);
        }

        return dim;
    }

    private void BuildPickerCard(EntMut dim)
    {
        Node(dim, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.IsPickerLayout)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((560f, 520f))
            .PaddingV((22f, 18f, 22f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        style.MarbleSlab(card);
        {
            Node(card)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 30f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(21)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.Title);

            Node(card, out var list)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(5f);
            {
                Node(list)
                    .IsDisabledF(() => data.VisibleRowCount > 0)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 36f))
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
                        .SizeV((0f, 40f))
                        .TextPaddingV((14f, 0f, 14f, 0f))
                        .TextF(() => data.GetRowLabel(slot))
                        .OnClickF(() => data.ActivatePickerRow(slot));
                    style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
                }
            }

            Node(card, out var btns)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(12f);
            {
                Node(btns, out var takeAll)
                    .IsDisabledF(() => data.Modal != ActivePlayModal.LootWindow)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "TAKE ALL (X)" : "TAKE ALL [X]")
                    .OnClickF(data.TakeAllLoot);
                style.StoneButton(takeAll, 0, () => true, isDanger: false);

                Node(btns, out var close)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]")
                    .OnClickF(data.ClosePicker);
                style.StoneButton(close, 1, () => false, isDanger: false);
            }
        }
    }

    private void BuildDialogCard(EntMut dim)
    {
        Node(dim, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => data.IsPickerLayout)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((640f, 360f))
            .PaddingV((26f, 20f, 26f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        style.MarbleSlab(card);
        {
            Node(card)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 30f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(22)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.Title);

            Node(card)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.BodyText);

            Node(card, out var riddleBox)
                .SizeWeightTypeV(SizeWeightType.Self)
                .IsDisabledF(() => data.Modal != ActivePlayModal.RiddlePrompt)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 46f))
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextPaddingV((14f, 0f, 14f, 0f))
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.RiddleAnswer);
            style.GoldFramedBox(riddleBox, () => true);

            Node(card, out var btns)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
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
}
