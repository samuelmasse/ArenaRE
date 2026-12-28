namespace ArenaRE;

/// <summary>Builds the centered scrollable Input Catalog picker modal for uncapturable and special hardware inputs.</summary>
[App]
public class AppModernControlsCatalogModalView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    AppModernControlsData data)
{
    /// <summary>Mounts the Input Catalog picker modal overlay under <paramref name="dim"/>.</summary>
    public void Build(EntMut dim)
    {
        var lastRev = -1L;
        EntMut listContainer = default;

        Node(dim, out var over)
            .IsFloatingV(true)
            .IsDisabledF(() => !IsVisible())
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim)
            .OnUpdateF(() =>
            {
                if (!IsVisible())
                    return;

                if (lastRev != data.CombinedRevision)
                {
                    lastRev = data.CombinedRevision;
                    RebuildRows(listContainer);
                }
            });
        {
            Node(over, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((656f, 480f))
                .PaddingV((24f, 26f, 24f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.OrnateMarbleWindow(box, false);
            {
                BuildHeader(box);

                BuildListSlab(box, out listContainer);
            }
        }
    }

    private void BuildListSlab(EntMut box, out EntMut listContainer)
    {
        Node(box, out var slab)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((10f, 8f, 8f, 8f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f)
            .IsScrollableV(true)
            .OnScrollF(w => data.Modals.ScrollCatalogWheel(w.Y));
        style.GoldFramedBox(slab, () => false);
        {
            Node(slab, out listContainer)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(5f);

            var bindings = ArenaRetroScrollbar.BindList(
                () => data.Modals.CatalogScroll, data.Modals.StepCatalogScroll, data.Modals.SetCatalogScrollFraction);
            scrollbar.AddVertical(slab, bindings, false);
        }
    }

    private bool IsVisible() =>
        data.Modals.ActionTarget.HasValue
        && data.Modals.IsCatalogOpen
        && !data.IsCapturing
        && !data.HasConflict;

    private void BuildHeader(EntMut box)
    {
        Node(box, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(bar, out var titles).SizeRelativeV((0f, 1f)).SizeWeightV(1f).InnerLayoutV(InnerLayout.VerticalList);
            {
                Node(titles).SizeRelativeV((1f, 0f)).SizeV((0f, 16f)).FontV(style.Fonts.Heading).FontSizeV(11)
                    .TextColorV(ArenaRetroPalette.MutedGold).TextV("PICK INPUT DIRECTLY");
                Node(titles).SizeRelativeV((1f, 0f)).SizeV((0f, 26f)).FontV(style.Fonts.Heading).FontSizeV(18)
                    .TextColorV(ArenaRetroPalette.BrightGold).TextV("INPUT CATALOG");
            }

            Node(bar, out var back)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((118f, 34f))
                .AlignmentV(Alignment.Vertical)
                .TextF(() => AppGamepadGlyphs.FormatBackButton(data.IsGamepadHintActive, style.ActiveGlyphStyle))
                .OnClickF(data.Modals.CloseCatalog);
            style.StoneButton(back, 0, () => false, false);
            back.Mutate().FontSizeV(13);
        }
    }

    private void RebuildRows(EntMut container)
    {
        NodesClear(container);
        var scroll = data.Modals.CatalogScroll;

        for (var i = 0; i < scroll.VisibleCount; i++)
            BuildCatalogRow(container, data.Modals.CatalogItems[scroll.ScrollOffset + i]);
    }

    private void BuildCatalogRow(EntMut container, InputCatalogEntry entry)
    {
        Node(container, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .PaddingV((10f, 4f, 10f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .OnClickF(() => data.Modals.PickCatalogEntry(entry));
        style.GoldFramedBox(row, () => false, () => row.IsHoveredR);
        {
            Node(row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((164f, 30f))
                .FontV(style.Fonts.Heading).FontSizeV(12).TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.DimLogGold).TextV(entry.Category.ToUpperInvariant());
            Node(row).SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Body).FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.FocusText).TextV(entry.Label);
            Node(row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((152f, 30f))
                .FontV(style.Fonts.Mono).FontSizeV(12).TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold).TextV(entry.Token);
        }
    }
}
