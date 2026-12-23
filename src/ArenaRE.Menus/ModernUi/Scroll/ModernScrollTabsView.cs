namespace ArenaRE;

/// <summary>Builds the three parchment tab bodies (Local Automap, Tamriel Travel Map, and Quest Journal).</summary>
[App]
public class ModernScrollTabsView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    RootUi ui,
    ModernScrollData data,
    ModernScrollAutomapView automapView)
{
    /// <summary>Mounts the Local Automap map canvas, inked compass rose, legend, and map notes.</summary>
    public void BuildLocalMapBody(EntMut body) => automapView.Build(body);

    /// <summary>Mounts the Tamriel World/Province map canvas and parchment province/city directory sidebar.</summary>
    public void BuildTamrielBody(EntMut body)
    {
        Node(body, out var split)
            .IsDisabledF(() => data.ActiveTab != ModernScrollTab.Tamriel)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(18f);
        {
            Node(split, out var mapFrame)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((0.63f, 1f))
                .ColorV(ArenaRetroPalette.RecessedBlack)
                .PaddingV((4f, 4f, 4f, 4f))
                .InnerSizingV(InnerSizing.None);
            ArenaRetroStyle.AddSolidBorder(mapFrame, ArenaRetroPalette.ParchmentBorder, 3f);
            {
                Node(mapFrame, out var mapCanvas)
                    .IsFloatingV(true)
                    .AlignmentV(Alignment.Center)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeF(() => ModernResponsiveLayout.FitAspect(mapFrame, ModernResponsiveLayout.ClassicScreenAspect, 8f, 8f))
                    .IsSelectableV(true)
                    .CursorF(() => CursorShape.Hand)
                    .TextureF(() => data.MapTexture)
                    .OnClickF(() =>
                    {
                        if (TryMapCanvasToClassic(mapCanvas, ui.Mouse.Position, out var pt))
                            data.Travel.ClickMap(pt);
                    })
                    .OnUpdateF(() =>
                    {
                        if (mapCanvas.IsHoveredR && TryMapCanvasToClassic(mapCanvas, ui.Mouse.Position, out var pt))
                            data.Travel.HoverMap(pt);
                    });
            }

            BuildTravelSidebar(split);
        }
    }

    /// <summary>Mounts the full-width parchment Quest Journal ledger with parchment page controls.</summary>
    public void BuildJournalBody(EntMut body)
    {
        Node(body, out var col)
            .IsDisabledF(() => data.ActiveTab != ModernScrollTab.Journal)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        {
            Node(col, out var topBar)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(12f);
            {
                Node(topBar)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Signboard)
                    .FontSizeV(26)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading)
                    .TextV("Adventurer's Logbook");

                automapView.BuildParchmentAction(topBar, "< PREV", 0, () => data.StepJournalPage(-1));

                Node(topBar)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((112f, 34f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(16)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.JournalPageLabel);

                automapView.BuildParchmentAction(topBar, "NEXT >", 1, () => data.StepJournalPage(1));
            }

            Node(col, out var ledger)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .ColorV(ArenaRetroPalette.ParchmentNoteFill)
                .PaddingV((20f, 14f, 20f, 14f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(4f)
                .IsScrollableV(true)
                .OnScrollF(w => data.ScrollJournalWheel(w.Y));
            ArenaRetroStyle.AddSolidBorder(ledger, ArenaRetroPalette.ParchmentBorder, 2f);
            {
                Node(ledger)
                    .IsDisabledF(() => data.JournalLineCount > 0)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 34f))
                    .FontV(style.Fonts.Body)
                    .FontSizeV(20)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextV("Your logbook holds no entries yet.");

                for (var i = 0; i < ModernScrollData.MaxVisibleJournalLines; i++)
                {
                    var slot = i;
                    Node(ledger)
                        .IsDisabledF(() => slot >= data.JournalLineCount)
                        .SizeRelativeV((1f, 0f))
                        .SizeTextRelativeV((0f, 1f))
                        .TextWrapV(true)
                        .FontF(() => data.IsJournalHeader(slot) ? style.Fonts.Heading : style.Fonts.Body)
                        .FontSizeF(() => data.IsJournalHeader(slot) ? 18 : 17)
                        .TextAlignmentV(Alignment.Left | Alignment.Top)
                        .TextColorF(() => data.IsJournalHeader(slot) ? ArenaRetroPalette.ParchmentHeading : ArenaRetroPalette.DarkInk)
                        .TextF(() => data.GetJournalLine(slot));
                }
            }
        }
    }

    private void BuildTravelSidebar(EntMut split)
    {
        var travel = data.Travel;
        Node(split, out var side)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(8f)
            .IsScrollableF(() => travel.CanScroll)
            .OnScrollF(w => travel.ScrollByWheel(w.Y));
        {
            Node(side, out var headRow)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight);
            {
                Node(headRow)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(18)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading)
                    .TextF(() => travel.Header);

                Node(headRow)
                    .IsDisabledF(() => !travel.CanScroll)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeTextRelativeV((1f, 0f))
                    .SizeV((0f, 26f))
                    .FontV(style.Fonts.Glyph)
                    .FontSizeV(13)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading)
                    .TextF(() => travel.RangeLabel);
            }

            Node(side, out var listRow)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, ModernScrollTravelData.MaxVisibleRows * 34f + (ModernScrollTravelData.MaxVisibleRows - 1) * 4f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(6f);
            {
                Node(listRow, out var list)
                    .SizeRelativeV((1f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(4f);
                {
                    for (var i = 0; i < ModernScrollTravelData.MaxVisibleRows; i++)
                    {
                        var slot = i;
                        Node(list, out var row)
                            .IsDisabledF(() => slot >= travel.RowCount)
                            .SizeRelativeV((1f, 0f))
                            .SizeV((0f, 34f))
                            .TextPaddingV((12f, 0f, 10f, 0f))
                            .TextF(() => travel.GetLabel(slot))
                            .TooltipF(() => travel.GetLabel(slot))
                            .OnClickF(() => travel.ActivateRow(slot));
                        style.Parchment.ParchmentRow(row, slot, () => travel.SelectedRow == slot);
                        row.Mutate().FontSizeV(15);
                    }
                }

                scrollbar.AddVertical(listRow, ArenaRetroScrollbar.BindList(
                    () => travel.ListScroll, travel.ScrollBy, travel.SetScrollFraction), true);
            }

            Node(side).SizeRelativeV((1f, 0f)).SizeWeightV(1f);

            Node(side, out var actions)
                .SizeWeightTypeV(SizeWeightType.Self)
                .IsDisabledF(() => !travel.IsInProvinceView)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 38f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(8f);
            {
                automapView.BuildParchmentAction(
                    actions, () => data.IsGamepadActive ? "FIND (X)" : "FIND [X]", 0, () => travel.TriggerAction(0));
                automapView.BuildParchmentAction(
                    actions, () => data.IsGamepadActive ? "TRAVEL (Y)" : "TRAVEL [Y]", 1, () => travel.TriggerAction(1));
                automapView.BuildParchmentAction(actions, "TAMRIEL", 2, () => travel.TriggerAction(2));
            }
        }
    }

    private static bool TryMapCanvasToClassic(EntMut canvas, Vec2 mousePos, out Vec2i classicPt)
    {
        classicPt = default;

        if (canvas.SizeR.X <= 1f || canvas.SizeR.Y <= 1f)
            return false;

        var rel = mousePos - canvas.PositionR;
        var u = rel.X / canvas.SizeR.X;
        var v = rel.Y / canvas.SizeR.Y;

        if (u < 0f || u >= 1f || v < 0f || v >= 1f)
            return false;

        classicPt = new((int)(u * ClassicFramebuffer.Width), (int)(v * ClassicFramebuffer.Height));
        return true;
    }
}
