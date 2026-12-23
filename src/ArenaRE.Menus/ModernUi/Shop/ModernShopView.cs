namespace ArenaRE;

/// <summary>
/// Ornate retro-2D Modern Shop, Tavern, Mages Guild, Temple, and Palace UI framed with authentic 1994
/// Celtic gold filigree over the live 3D interior: hammered-gold signboard, compact service menu,
/// clean multi-column stock catalog (NAME | SPECS | WEIGHT | PRICE), haggle, and spell preview.
/// </summary>
[App]
public class ModernShopView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ArenaRetroScrollText scrollText,
    ModernShopData data,
    ModernShopModalOverlayView modalOverlay)
{
    private readonly ModernTextScroll quoteScroll = new();

    /// <summary>Refreshes shop state and processes Modern KBM/Controller controls.</summary>
    public void Update(ShopServiceState shop) => data.Update(shop, true);

    /// <summary>Refreshes shop state and optionally processes Modern KBM/Controller controls.</summary>
    public void Update(ShopServiceState shop, bool pollInput) => data.Update(shop, pollInput);

    /// <summary>Clears cached shop references on exit.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern Shop overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            BuildTopSignboardRow(root);
            BuildServiceMenuLayout(root);
            BuildStockCatalogWindow(root);
            modalOverlay.BuildHaggleWindow(root);
            modalOverlay.BuildSpellPreviewScroll(root);
            modalOverlay.BuildFooterBar(root);
            modalOverlay.Build(root);
        }

        return root;
    }

    private void BuildTopSignboardRow(EntMut root)
    {
        Node(root, out var top)
            .IsFloatingV(true).AlignmentV(Alignment.Top | Alignment.Horizontal).OffsetV((0f, 14f))
            .SizeRelativeV((0.94f, 0f)).SizeV((0f, 60f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(14f);
        Node(top).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((164f, 60f));
        Node(top, out var board).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextF(() => data.SignboardTitle);
        style.ShopSignboard(board);
        Node(top, out var purse)
            .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((164f, 48f))
            .AlignmentV(Alignment.Vertical).PaddingV((12f, 6f, 12f, 6f));
        style.GranitePanel(purse, addRivets: true);
        Node(purse)
            .SizeRelativeV((1f, 1f)).FontV(style.Fonts.Heading).FontSizeV(18)
            .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.BrightGold)
            .TextShadowOffsetV((2f, 2f)).TextShadowColorV(ArenaRetroPalette.Black).TextF(() => data.GoldText);
    }

    private void BuildServiceMenuLayout(EntMut root)
    {
        Node(root, out var layer)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Overlay != ShopOverlayKind.None)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            Node(layer, out var menu)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Left | Alignment.Bottom)
                .OffsetV((28f, -64f))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((400f, 0f))
                .SizeInnerSumRelativeV((0f, 1f))
                .PaddingV((24f, 20f, 24f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(7f)
                .IsScrollableF(() => data.CanScroll)
                .OnScrollF(w => data.ScrollWheel(w.Y));
            style.OrnateMarbleWindow(menu, tealVariant: false);
            {
                Node(menu)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 26f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(18)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextShadowOffsetV((2f, 2f))
                    .TextShadowColorV(ArenaRetroPalette.Black)
                    .TextF(() => data.LeftHeading);

                Node(menu)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 2f))
                    .ColorV(ArenaRetroPalette.FiligreeGoldRule);

                for (var i = 0; i < ModernShopData.MaxVisibleRows; i++)
                {
                    var slot = i;
                    Node(menu, out var row)
                        .IsDisabledF(() => slot >= data.VisibleRowCount)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, 38f))
                        .TextPaddingV((14f, 0f, 14f, 0f))
                        .TextF(() => data.GetRow(slot).Name)
                        .TooltipF(() => data.GetRow(slot).Name)
                        .OnClickF(() => data.ActivateRow(slot));
                    style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
                }
            }

            Node(layer, out var quote)
                .IsFloatingV(true)
                .IsDisabledF(() => data.DialogueText.Length == 0)
                .AlignmentV(Alignment.Right | Alignment.Bottom)
                .OffsetV((-28f, -64f))
                .SizeRelativeV((0.48f, 0f))
                .SizeV((0f, 168f))
                .PaddingV((24f, 18f, 18f, 18f));
            style.OrnateMarbleWindow(quote, tealVariant: false);
            {
                scrollText.Add(quote, quoteScroll, new(
                    () => data.DialogueText,
                    style.Fonts.Body,
                    19,
                    () => ArenaRetroPalette.ClassicYellow,
                    () => Alignment.Left | Alignment.Top,
                    false,
                    true,
                    0f));
            }
        }
    }

    private void BuildStockCatalogWindow(EntMut root)
    {
        Node(root, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Overlay != ShopOverlayKind.List)
            .AlignmentV(Alignment.Center)
            .OffsetV((0f, 10f))
            .SizeRelativeV((0.86f, 0f))
            .SizeF(() => ModernResponsiveLayout.FitHeight(root, 0f, 558f, 96f))
            .PaddingV((26f, 22f, 26f, 20f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(8f)
            .IsScrollableF(() => data.CanScroll)
            .OnScrollF(w => data.ScrollWheel(w.Y));
        style.OrnateMarbleWindow(card, tealVariant: false);
        {
            BuildCatalogHeader(card);
            BuildCatalogColumnHeaders(card);

            Node(card, out var listRow)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                Node(listRow, out var list)
                    .SizeRelativeV((1f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(5f);
                {
                    for (var i = 0; i < ModernShopData.MaxVisibleRows; i++)
                        BuildCatalogRow(list, i);
                }

                scrollbar.AddVertical(listRow, ArenaRetroScrollbar.BindList(
                    () => data.ListScroll, data.ScrollRows, data.SetScrollFraction), false);
            }

            BuildCatalogBottomBar(card);
        }
    }

    private void BuildCatalogHeader(EntMut card)
    {
        Node(card, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.LeftHeading);

            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((220f, 28f))
                .FontV(style.Fonts.Body)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => data.ScrollLabel);
        }
    }

    private void BuildCatalogColumnHeaders(EntMut card)
    {
        Node(card, out var hdr)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 24f))
            .PaddingV((14f, 0f, 14f, 0f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddColHeader(hdr, "ITEM", 0f, Alignment.Left | Alignment.Vertical, weight: true);
            AddColHeader(hdr, () => data.Spec1Header, 110f, Alignment.Center);
            AddColHeader(hdr, () => data.Spec2Header, 110f, Alignment.Center);
            AddColHeader(hdr, () => data.PriceHeader, 130f, Alignment.Right | Alignment.Vertical);
        }

        Node(card)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 2f))
            .ColorV(ArenaRetroPalette.FiligreeGoldRule);
    }

    private void BuildCatalogRow(EntMut list, int slot)
    {
        Node(list, out var row)
            .IsDisabledF(() => slot >= data.VisibleRowCount)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((14f, 0f, 14f, 0f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f)
            .TooltipF(() => data.GetRow(slot).Name)
            .OnClickF(() => data.ActivateRow(slot));
        style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => style.IsHighlighted(row, () => data.SelectedSlot == slot)
                    ? ArenaRetroPalette.BrightGold
                    : ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.GetRow(slot).Name);

            AddRowCell(row, () => data.GetRow(slot).Spec1, 110f, Alignment.Center, ArenaRetroPalette.MutedGold);
            AddRowCell(row, () => data.GetRow(slot).Spec2, 110f, Alignment.Center, ArenaRetroPalette.MutedGold);
            AddRowCell(row, () => data.GetRow(slot).Price, 130f, Alignment.Right | Alignment.Vertical, ArenaRetroPalette.BrightGold);
        }
    }

    private void BuildCatalogBottomBar(EntMut card)
    {
        Node(card, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 40f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(bar, out var back)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((156f, 40f))
                .TextF(() => data.IsGamepadActive ? "BACK (B)" : "BACK [Esc]")
                .OnClickF(data.BackOrLeave);
            style.StoneButton(back, 3, () => false, isDanger: false);
            back.Mutate().FontSizeV(16);

            Node(bar)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f);

            AddScrollBtn(bar, "< PREV", 0, -4);
            AddScrollBtn(bar, "NEXT >", 1, 4);
        }
    }

    private void AddScrollBtn(EntMut bar, string label, int stagger, int delta)
    {
        Node(bar, out var btn)
            .IsDisabledF(() => !data.CanScroll)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((116f, 40f))
            .TextV(label)
            .OnClickF(() => data.ScrollRows(delta));
        style.StoneButton(btn, stagger, () => false, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }

    private void AddColHeader(EntMut parent, string label, float width, Alignment align, bool weight) =>
        AddColHeader(parent, () => label, width, align, weight);

    private void AddColHeader(EntMut parent, Func<string> label, float width, Alignment align) =>
        AddColHeader(parent, label, width, align, false);

    private void AddColHeader(EntMut parent, Func<string> label, float width, Alignment align, bool weight)
    {
        var n = Node(parent)
            .FontV(style.Fonts.Heading)
            .FontSizeV(14)
            .TextAlignmentV(align)
            .TextColorV(ArenaRetroPalette.MutedGold)
            .TextF(() => label());

        if (weight)
            n.SizeRelativeV((0f, 1f)).SizeWeightV(1f);
        else n.SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((width, 24f));
    }

    private void AddRowCell(EntMut row, Func<string> text, float width, Alignment align, Vec4 color) =>
        Node(row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, 38f))
            .FontV(style.Fonts.Body)
            .FontSizeV(17)
            .TextAlignmentV(align)
            .TextColorV(color)
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black)
            .TextF(() => text());
}
