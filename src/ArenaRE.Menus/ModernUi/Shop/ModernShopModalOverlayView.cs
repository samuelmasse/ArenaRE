namespace ArenaRE;

/// <summary>Mounts the Yes/No, Numeric Input, and MessageBox modal overlay for <see cref="ModernShopView"/>.</summary>
[App]
public class ModernShopModalOverlayView(ArenaRetroStyle style, ModernShopData data)
{
    /// <summary>Mounts the modal dim layer and beveled dialog box under <paramref name="root"/>.</summary>
    public void Build(EntMut root)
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
                .SizeV((560f, 290f))
                .PaddingV((24f, 20f, 24f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.MarbleSlab(box);
            {
                Node(box)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 28f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(20)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextF(() => data.ModalTitle);

                Node(box)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .TextWrapV(true)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(19)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.FocusText)
                    .TextF(() => data.ModalBody);

                Node(box, out var btns)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 44f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(12f);
                {
                    AddModalBtn(btns, () => data.ModalPrimaryLabel, () => true, 0, true);
                    AddModalBtn(btns, () => data.ModalSecondaryLabel, () => data.ModalSecondaryLabel.Length > 0, 1, false);
                    AddModalBtn(btns, () => data.ModalThirdLabel, () => data.ModalThirdLabel.Length > 0, 2, false);
                }
            }
        }
    }

    private void AddModalBtn(EntMut row, Func<string> label, Func<bool> visible, int choice, bool primary)
    {
        Node(row, out var btn)
            .IsDisabledF(() => !visible())
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextF(() => label())
            .OnClickF(() => data.ResolveModal(choice));
        style.StoneButton(btn, choice, () => primary, isDanger: false);
    }
}
