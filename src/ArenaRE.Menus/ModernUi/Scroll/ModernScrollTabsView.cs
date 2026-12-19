namespace ArenaRE;

/// <summary>Builds the three parchment tab bodies (Local Automap, Tamriel Travel Map, and Quest Journal).</summary>
[App]
public class ModernScrollTabsView(ArenaRetroStyle style, ModernScrollData data)
{
    /// <summary>Mounts the Local Automap map canvas, legend, map notes, and inline note editor.</summary>
    public void BuildLocalMapBody(EntMut body)
    {
        Node(body, out var split)
            .IsDisabledF(() => data.ActiveTab != ModernScrollTab.LocalMap)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(18f);
        {
            BuildAutomapCanvas(split);
            BuildAutomapSidebar(split);
        }
    }

    /// <summary>Mounts the Tamriel World/Province map canvas and province/city directory sidebar.</summary>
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

    /// <summary>Mounts the full-width parchment Quest Journal ledger with page controls.</summary>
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
                .SizeV((0f, 38f))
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

                BuildSmallActionButton(topBar, "< PREV", 0, () => data.StepJournalPage(-1));
                Node(topBar)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((112f, 34f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(16)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.JournalPageLabel);
                BuildSmallActionButton(topBar, "NEXT >", 1, () => data.StepJournalPage(1));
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

    private void BuildAutomapCanvas(EntMut split)
    {
        Node(split, out var left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0.63f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(8f);
        {
            Node(left, out var frame)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .ColorV(ArenaRetroPalette.ParchmentNoteFill)
                .PaddingV((4f, 4f, 4f, 4f));
            ArenaRetroStyle.AddSolidBorder(frame, ArenaRetroPalette.ParchmentBorder, 3f);
            {
                Node(frame)
                    .SizeRelativeV((1f, 1f))
                    .TextureF(() => data.MapTexture);
            }

            Node(left, out var panRow)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 36f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(8f);
            {
                BuildSmallActionButton(panRow, "N", 0, () => data.PanAutomap(0, -1));
                BuildSmallActionButton(panRow, "S", 1, () => data.PanAutomap(0, 1));
                BuildSmallActionButton(panRow, "W", 2, () => data.PanAutomap(-1, 0));
                BuildSmallActionButton(panRow, "E", 3, () => data.PanAutomap(1, 0));
                BuildSmallActionButton(panRow, "CENTER [C]", 4, data.CenterAutomap);
                BuildSmallActionButton(panRow, "+ NOTE [N]", 5, data.BeginAddNote);
            }
        }
    }

    private void BuildAutomapSidebar(EntMut split)
    {
        Node(split, out var side)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        {
            AddParchmentHeading(side, "LEGEND");
            Node(side, out var legend)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 128f))
                .ColorV(ArenaRetroPalette.ParchmentNoteFill)
                .PaddingV((12f, 8f, 12f, 8f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(5f);
            ArenaRetroStyle.AddSolidBorder(legend, ArenaRetroPalette.ParchmentBorder, 2f);
            {
                AddLegendRow(legend, ArenaRetroPalette.BrightGold, "You (Facing Arrow)");
                AddLegendRow(legend, new(0.32f, 0.24f, 0.16f, 1f), "Explored Walls & Corridors");
                AddLegendRow(legend, new(0.82f, 0.22f, 0.18f, 1f), "Doors, Shops & Guilds");
                AddLegendRow(legend, ArenaRetroPalette.ArenaGreen, "Stairs, Gates & Exits");
                AddLegendRow(legend, ArenaRetroPalette.SpellBlue, "Water & Chasms");
            }

            AddParchmentHeading(side, "MAP NOTES");
            Node(side, out var editor)
                .SizeWeightTypeV(SizeWeightType.Self)
                .IsDisabledF(() => !data.IsEditingNote)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 92f))
                .ColorV(ArenaRetroPalette.ParchmentNoteFill)
                .PaddingV((10f, 8f, 10f, 8f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(6f);
            ArenaRetroStyle.AddSolidBorder(editor, ArenaRetroPalette.ParchmentHeading, 2f);
            {
                Node(editor)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 30f))
                    .FontV(style.Fonts.Body)
                    .FontSizeV(18)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.NoteDraftDisplay);

                Node(editor, out var edBtns)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 34f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSpacingV(8f);
                {
                    BuildSmallActionButton(edBtns, "SAVE", 0, () => data.FinishNoteEdit(true));
                    BuildSmallActionButton(edBtns, "CANCEL", 1, () => data.FinishNoteEdit(false));
                }
            }

            Node(side, out var notesList)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(6f);
            {
                Node(notesList)
                    .IsDisabledF(() => data.NoteCount > 0 || data.IsEditingNote)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 30f))
                    .FontV(style.Fonts.Body)
                    .FontSizeV(17)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.NotesAllowed ? "No map notes yet. Press N to add one." : "Notes unavailable in wilderness.");

                for (var i = 0; i < ModernScrollData.MaxVisibleNotes; i++)
                {
                    var slot = i;
                    Node(notesList, out var card)
                        .IsDisabledF(() => slot >= data.NoteCount)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, 34f))
                        .ColorV(ArenaRetroPalette.ParchmentNoteFill)
                        .IsSelectableV(true)
                        .CursorF(() => CursorShape.Hand)
                        .FontV(style.Fonts.Body)
                        .FontSizeV(17)
                        .TextPaddingV((10f, 0f, 10f, 0f))
                        .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                        .TextColorV(ArenaRetroPalette.DarkInk)
                        .TextF(() => data.GetNoteLabel(slot))
                        .OnClickF(() => data.EditNoteSlot(slot));
                    ArenaRetroStyle.AddSolidBorder(card, ArenaRetroPalette.ParchmentBorder, 2f);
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
                    style.StoneButton(row, slot, () => travel.SelectedRow == slot, isDanger: false);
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
                BuildSmallActionButton(actions, "FIND [X]", 0, () => travel.TriggerAction(0));
                BuildSmallActionButton(actions, "TRAVEL [Y]", 1, () => travel.TriggerAction(1));
                BuildSmallActionButton(actions, "TAMRIEL", 2, () => travel.TriggerAction(2));
            }
        }
    }

    private void AddParchmentHeading(EntMut parent, string text) =>
        Node(parent).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 24f))
            .FontV(style.Fonts.Heading).FontSizeV(17).TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.ParchmentHeading).TextV(text);

    private void AddLegendRow(EntMut parent, Vec4 swatch, string text)
    {
        Node(parent, out var row).SizeRelativeV((1f, 0f)).SizeV((0f, 19f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(8f);
        {
            Node(row, out var box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero)
                .AlignmentV(Alignment.Vertical).SizeV((14f, 14f)).ColorV(swatch);
            ArenaRetroStyle.AddSolidBorder(box, ArenaRetroPalette.Black, 1.5f);

            Node(row).SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Body).FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.DarkInk).TextV(text);
        }
    }

    private void BuildSmallActionButton(EntMut parent, string label, int stagger, Action onClick)
    {
        Node(parent, out var btn).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV(Vec2.Zero).SizeTextRelativeV((1f, 0f)).SizeV((24f, 34f))
            .TextV(label).OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }
}
