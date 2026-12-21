namespace ArenaRE;

/// <summary>Builds the three parchment tab bodies (Local Automap, Tamriel Travel Map, and Quest Journal).</summary>
[App]
public class ModernScrollTabsView(
    ArenaRetroStyle style,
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
                .PaddingV((4f, 4f, 4f, 4f));
            ArenaRetroStyle.AddSolidBorder(mapFrame, ArenaRetroPalette.ParchmentBorder, 3f);
            {
                Node(mapFrame)
                    .SizeRelativeV((1f, 1f))
                    .TextureF(() => data.MapTexture);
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
                .InnerSpacingV(4f);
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
                        .SizeV((0f, 22f))
                        .FontF(() => data.IsJournalHeader(slot) ? style.Fonts.Heading : style.Fonts.Body)
                        .FontSizeF(() => data.IsJournalHeader(slot) ? 18 : 17)
                        .TextAlignmentV(Alignment.Left | Alignment.Vertical)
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
            .InnerSpacingV(8f);
        {
            Node(side)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextF(() => travel.Header);

            Node(side, out var list)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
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
                        .OnClickF(() => travel.ActivateRow(slot));
                    style.Parchment.ParchmentRow(row, slot, () => travel.SelectedRow == slot);
                    row.Mutate().FontSizeV(15);
                }
            }

            Node(side, out var actions)
                .SizeWeightTypeV(SizeWeightType.Self)
                .IsDisabledF(() => !travel.IsInProvinceView)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 38f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(8f);
            {
                automapView.BuildParchmentAction(actions, "FIND [X]", 0, () => travel.TriggerAction(0));
                automapView.BuildParchmentAction(actions, "TRAVEL [Y]", 1, () => travel.TriggerAction(1));
                automapView.BuildParchmentAction(actions, "TAMRIEL", 2, () => travel.TriggerAction(2));
            }
        }
    }
}
