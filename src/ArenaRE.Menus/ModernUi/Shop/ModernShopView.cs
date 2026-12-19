namespace ArenaRE;

/// <summary>
/// Retro-2D Modern Shop, Tavern, Mages Guild, Temple, and Palace UI framed over the live 100%-height 3D interior:
/// hammered-gold blackletter signboard, gold purse readout, dark-indigo marble service/stock slab,
/// interactive haggle stepper (-/+ &amp; LT/RT), Guild Spell Preview, and confirmation modals.
/// </summary>
[App]
public class ModernShopView(ArenaRetroStyle style, ModernShopData data, ModernShopModalOverlayView modalOverlay)
{
    /// <summary>Refreshes shop state and processes Modern KBM/Controller controls.</summary>
    public void Update(ShopServiceState shop) => data.Update(shop);

    /// <summary>Clears cached shop references on exit.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern Shop overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .PaddingV((28f, 18f, 28f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        {
            BuildTopSignboardRow(root);

            Node(root, out var mid)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(20f);
            {
                BuildLeftMenuOrStockSlab(mid);
                BuildRightMerchantSlab(mid);
            }

            BuildFooterBar(root);
            modalOverlay.Build(root);
        }

        return root;
    }

    private void BuildTopSignboardRow(EntMut root)
    {
        Node(root, out var top)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 64f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(14f);
        {
            Node(top, out var spacer)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((164f, 64f));

            Node(top, out var board)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextF(() => data.SignboardTitle);
            style.ShopSignboard(board);

            Node(top, out var purse)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((164f, 52f))
                .AlignmentV(Alignment.Vertical)
                .PaddingV((12f, 6f, 12f, 6f));
            style.GranitePanel(purse, addRivets: true);
            {
                Node(purse)
                    .SizeRelativeV((1f, 1f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(18)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextShadowOffsetV((2f, 2f))
                    .TextShadowColorV(ArenaRetroPalette.Black)
                    .TextF(() => data.GoldText);
            }
        }
    }

    private void BuildLeftMenuOrStockSlab(EntMut mid)
    {
        Node(mid, out var left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0.46f, 1f))
            .PaddingV((18f, 16f, 18f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        style.MarbleSlab(left);
        {
            Node(left)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.LeftHeading);

            Node(left, out var list)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(6f);
            {
                for (var i = 0; i < ModernShopData.MaxVisibleRows; i++)
                {
                    var slot = i;
                    Node(list, out var row)
                        .IsDisabledF(() => slot >= data.VisibleRowCount)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, 40f))
                        .TextPaddingV((14f, 0f, 12f, 0f))
                        .TextF(() => data.GetRowLabel(slot))
                        .OnClickF(() => data.ActivateRow(slot));
                    style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
                }
            }

            Node(left, out var backBtn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 42f))
                .TextF(() => data.Overlay == ShopOverlayKind.None ? "LEAVE [Esc]" : "BACK [Esc]")
                .OnClickF(data.BackOrLeave);
            style.StoneButton(backBtn, 3, () => false, isDanger: false);
        }
    }

    private void BuildRightMerchantSlab(EntMut mid)
    {
        Node(mid, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((20f, 16f, 20f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        style.MarbleSlab(right);
        {
            Node(right)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.Overlay == ShopOverlayKind.SpellPreview ? data.SpellPreviewBody : data.DialogueText);

            BuildHaggleControls(right);
            BuildSpellPreviewControls(right);
        }
    }

    private void BuildHaggleControls(EntMut right)
    {
        Node(right, out var box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .IsDisabledF(() => data.Overlay != ShopOverlayKind.Haggle)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 194f))
            .PaddingV((16f, 14f, 16f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(10f);
        style.GranitePanel(box, addRivets: true);
        {
            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => $"{data.HaggleTitle}  -  ASKING: {data.HaggleAskText}");

            Node(box, out var stepper)
                .IsDisabledF(() => !data.HaggleCanCounter)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                AddStepBtn(stepper, "-", 0, () => data.StepOffer(-1));

                Node(stepper, out var valBox)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(22)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.ArenaGreen)
                    .TextF(() => data.HaggleOfferText);
                style.GoldFramedBox(valBox, () => false);

                AddStepBtn(stepper, "+", 1, () => data.StepOffer(1));
            }

            Node(box, out var btns)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                Node(btns, out var offerBtn)
                    .IsDisabledF(() => !data.HaggleCanCounter)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextV("OFFER [X]")
                    .OnClickF(data.SubmitHaggleOffer);
                style.StoneButton(offerBtn, 0, () => false, isDanger: false);

                Node(btns, out var buyBtn)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextV("ACCEPT [Enter]")
                    .OnClickF(data.AcceptHagglePrice);
                style.StoneButton(buyBtn, 1, () => true, isDanger: false);

                Node(btns, out var refBtn)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextV("REFUSE")
                    .OnClickF(data.RefuseHaggle);
                style.StoneButton(refBtn, 2, () => false, isDanger: true);
            }
        }
    }

    private void BuildSpellPreviewControls(EntMut right)
    {
        Node(right, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .IsDisabledF(() => data.Overlay != ShopOverlayKind.SpellPreview)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 46f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(12f);
        {
            Node(row, out var buy)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextV("BUY SPELL [Enter]")
                .OnClickF(() => data.ResolveSpellPreview(true));
            style.StoneButton(buy, 0, () => true, isDanger: false);

            Node(row, out var back)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextV("BACK [Esc]")
                .OnClickF(() => data.ResolveSpellPreview(false));
            style.StoneButton(back, 1, () => false, isDanger: false);
        }
    }

    private void AddStepBtn(EntMut parent, string label, int stagger, Action onClick)
    {
        Node(parent, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((54f, 44f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
    }

    private void BuildFooterBar(EntMut root)
    {
        Node(root, out var footer)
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
                style.AddKeycapPrompt(kbm, "Enter", "Select / Accept");
                style.AddKeycapPrompt(kbm, "- / +", "Adjust Offer");
                style.AddKeycapPrompt(kbm, "X", "Counter-Offer");
                style.AddKeycapPrompt(kbm, "Esc", "Back / Leave");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Select / Buy");
                style.AddGamepadPrompt(pad, "LT/RT", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Offer -/+");
                style.AddGamepadPrompt(pad, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Offer");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back / Leave");
            }
        }
    }
}
