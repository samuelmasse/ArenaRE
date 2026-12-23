namespace ArenaRE;

/// <summary>
/// Builds the parchment Local Automap tab body: interactive map canvas with right-click drag panning
/// and left-click note placement, authentic inked <c>AUTOMAP.IMG</c> compass rose, legend, and notes.
/// </summary>
[App]
public class ModernScrollAutomapView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ModernScrollData data,
    RootUi ui,
    RootMouse mouse)
{
    private DragState drag;

    /// <summary>Mounts the Local Automap split view under <paramref name="body"/>.</summary>
    public void Build(EntMut body)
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

    /// <summary>Builds a compact aged-parchment action button sized to its label.</summary>
    public void BuildParchmentAction(EntMut parent, Func<string> label, int stagger, Action onClick)
    {
        Node(parent, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((28f, 34f))
            .TextF(() => label())
            .OnClickF(onClick);
        style.Parchment.ParchmentButton(btn, stagger, () => false, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }

    /// <summary>Builds a compact aged-parchment action button sized to a static label.</summary>
    public void BuildParchmentAction(EntMut parent, string label, int stagger, Action onClick) =>
        BuildParchmentAction(parent, () => label, stagger, onClick);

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
                .PaddingV((4f, 4f, 4f, 4f))
                .InnerSizingV(InnerSizing.None);
            ArenaRetroStyle.AddSolidBorder(frame, ArenaRetroPalette.ParchmentBorder, 3f);
            {
                Node(frame, out var canvas)
                    .IsFloatingV(true)
                    .AlignmentV(Alignment.Center)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeF(() => ModernResponsiveLayout.FitAspect(frame, ModernResponsiveLayout.AutomapDisplayAspect, 8f, 8f))
                    .IsSelectableV(true)
                    .CursorF(() => CursorShape.Hand)
                    .TextureF(() => data.MapTexture)
                    .OnClickF(() => HandleCanvasLeftClick(canvas))
                    .OnUpdateF(() => UpdateCanvasRightDrag(canvas));
            }

            Node(left, out var toolRow)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 36f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                BuildParchmentAction(toolRow, () => data.IsGamepadActive ? "CENTER (X)" : "CENTER [C]", 0, data.CenterAutomap);
                BuildParchmentAction(toolRow, () => data.IsGamepadActive ? "+ NOTE (Y)" : "+ NOTE [N]", 1, data.BeginAddNote);

                Node(toolRow)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(15)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading)
                    .TextF(() => data.IsGamepadActive
                        ? "Left Stick: Pan  |  Right Stick: Notes"
                        : "Left-click: Note  |  Right-drag: Pan");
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
            BuildCompassAndLegendRow(side);
            BuildNotesSection(side);
        }
    }

    private void BuildCompassAndLegendRow(EntMut side)
    {
        Node(side, out var topRow)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 134f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            BuildInkedCompassRose(topRow);

            Node(topRow, out var legendCol)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(4f);
            {
                AddHeading(legendCol, "LEGEND");

        Node(legendCol, out var legend)
            .SizeRelativeV((1f, 0f)).SizeV((0f, 108f)).ColorV(ArenaRetroPalette.ParchmentNoteFill)
            .PaddingV((10f, 6f, 10f, 6f)).InnerLayoutV(InnerLayout.VerticalList).InnerSpacingV(3f);
        ArenaRetroStyle.AddSolidBorder(legend, ArenaRetroPalette.ParchmentBorder, 2f);
        AddLegendRow(legend, ArenaRetroPalette.BrightGold, "You (Facing)");
        AddLegendRow(legend, new(0.32f, 0.24f, 0.16f, 1f), "Walls & Halls");
        AddLegendRow(legend, new(0.82f, 0.22f, 0.18f, 1f), "Doors & Shops");
        AddLegendRow(legend, ArenaRetroPalette.ArenaGreen, "Stairs & Exits");
        AddLegendRow(legend, ArenaRetroPalette.SpellBlue, "Water & Pits");
            }
        }
    }

    private void BuildInkedCompassRose(EntMut parent)
    {
        Node(parent, out var box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((136f, 134f))
            .ColorV(ArenaRetroPalette.ParchmentNoteFill)
            .PaddingV((6f, 6f, 6f, 6f))
            .InnerSizingV(InnerSizing.None);
        ArenaRetroStyle.AddSolidBorder(box, ArenaRetroPalette.ParchmentBorder, 2f);
        {
            Node(box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((118f, 102f))
                .TextureF(() => style.Sprites.AutomapCompass);

            AddCompassHotspot(box, Alignment.Top | Alignment.Horizontal, (44f, 34f), "Pan North", () => data.PanAutomap(0, -1));
            AddCompassHotspot(box, Alignment.Bottom | Alignment.Horizontal, (44f, 34f), "Pan South", () => data.PanAutomap(0, 1));
            AddCompassHotspot(box, Alignment.Left | Alignment.Vertical, (36f, 44f), "Pan West", () => data.PanAutomap(-1, 0));
            AddCompassHotspot(box, Alignment.Right | Alignment.Vertical, (36f, 44f), "Pan East", () => data.PanAutomap(1, 0));
            AddCompassHotspot(box, Alignment.Center, (34f, 34f), "Center on Player", data.CenterAutomap);
        }
    }

    private static void AddCompassHotspot(EntMut box, Alignment align, Vec2 size, string tip, Action onClick) =>
        Node(box)
            .IsFloatingV(true)
            .AlignmentV(align)
            .SizeRelativeV(Vec2.Zero)
            .SizeV(size)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TooltipV(tip)
            .OnClickF(onClick);

    private void BuildNotesSection(EntMut side)
    {
        Node(side, out var headRow)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 22f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight);
        {
            Node(headRow)
                .SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Heading).FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading).TextV("MAP NOTES");
            Node(headRow)
                .IsDisabledF(() => !data.CanScrollNotes).SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero).SizeTextRelativeV((1f, 0f)).SizeV((0f, 22f))
                .FontV(style.Fonts.Glyph).FontSizeV(12).TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading).TextF(() => data.NotesRangeLabel);
        }

        Node(side, out var editor)
            .SizeWeightTypeV(SizeWeightType.Self)
            .IsDisabledF(() => !data.IsEditingNote)
            .SizeRelativeV((1f, 0f)).SizeV((0f, 92f))
            .ColorV(ArenaRetroPalette.ParchmentNoteFill).PaddingV((10f, 8f, 10f, 8f))
            .InnerLayoutV(InnerLayout.VerticalList).InnerSpacingV(6f);
        ArenaRetroStyle.AddSolidBorder(editor, ArenaRetroPalette.ParchmentHeading, 2f);
        {
            Node(editor).SizeRelativeV((1f, 0f)).SizeV((0f, 30f)).FontV(style.Fonts.Body).FontSizeV(18)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.DarkInk).TextF(() => data.NoteDraftDisplay);
            Node(editor, out var edBtns).SizeRelativeV((1f, 0f)).SizeV((0f, 34f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(8f);
            {
                BuildParchmentAction(edBtns, "SAVE", 0, () => data.FinishNoteEdit(true));
                BuildParchmentAction(edBtns, "CANCEL", 1, () => data.FinishNoteEdit(false));
            }
        }

        Node(side, out var notesRow)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f)).SizeV((0f, 234f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(6f)
            .IsScrollableF(() => data.CanScrollNotes).OnScrollF(w => data.ScrollNotesWheel(w.Y));
        {
            Node(notesRow, out var notesList)
                .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.VerticalList).InnerSpacingV(6f);
            {
                Node(notesList)
                    .IsDisabledF(() => data.NoteCount > 0 || data.IsEditingNote)
                    .SizeRelativeV((1f, 0f)).SizeV((0f, 38f)).TextWrapV(true)
                    .FontV(style.Fonts.Body).FontSizeV(16)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.NotesAllowed
                        ? "Click any spot on the map (or press N) to ink a note."
                        : "Map notes are unavailable in wilderness.");

                for (var i = 0; i < ModernScrollData.MaxVisibleNotes; i++)
                {
                    var slot = i;
                    Node(notesList, out var card)
                        .IsDisabledF(() => slot >= data.NoteCount)
                        .SizeRelativeV((1f, 0f)).SizeV((0f, 34f)).TextPaddingV((10f, 0f, 10f, 0f))
                        .TextF(() => data.GetNoteLabel(slot)).TooltipF(() => data.GetNoteLabel(slot))
                        .OnClickF(() => data.EditNoteSlot(slot));
                    style.Parchment.ParchmentRow(card, slot, () => false);
                    card.Mutate().FontSizeV(16);
                }
            }

            scrollbar.AddVertical(notesRow, ArenaRetroScrollbar.BindList(
                () => data.NoteScroll, data.ScrollNotesBy, data.SetNotesScrollFraction), true);
        }
    }

    private void HandleCanvasLeftClick(EntMut canvas)
    {
        if (data.ActiveTab != ModernScrollTab.LocalMap || data.IsEditingNote || !data.NotesAllowed)
            return;

        if (canvas.SizeR.X <= 1f || canvas.SizeR.Y <= 1f)
            return;

        var rel = ui.Mouse.Position - canvas.PositionR;
        var u = Math.Clamp(rel.X / canvas.SizeR.X, 0f, 0.999f);
        var v = Math.Clamp(rel.Y / canvas.SizeR.Y, 0f, 0.999f);
        var sx = AutomapRules.ViewportOriginX + (int)(u * AutomapRules.ViewCols * AutomapRules.CellPixels);
        var sy = AutomapRules.ViewportOriginY + (int)(v * AutomapRules.ViewRows * AutomapRules.CellPixels);
        data.BeginNoteAtScreenPos(sx, sy);
    }

    private void UpdateCanvasRightDrag(EntMut canvas)
    {
        if (data.ActiveTab != ModernScrollTab.LocalMap || data.IsEditingNote || !mouse.IsSecondaryDown())
        {
            drag.IsActive = false;
            return;
        }

        if (!drag.IsActive)
        {
            if (!canvas.IsHoveredR)
                return;

            drag.IsActive = true;
            drag.LastPos = ui.Mouse.Position;
            drag.Accum = Vec2.Zero;
            return;
        }

        var cur = ui.Mouse.Position;
        drag.Accum += cur - drag.LastPos;
        drag.LastPos = cur;
        var stepX = MathF.Max(8f, canvas.SizeR.X / AutomapRules.ViewCols);
        var stepY = MathF.Max(8f, canvas.SizeR.Y / AutomapRules.ViewRows);
        DrainDragAxis(ref drag.Accum.X, stepX, dx => data.PanAutomap(dx, 0));
        DrainDragAxis(ref drag.Accum.Y, stepY, dy => data.PanAutomap(0, dy));
    }

    private static void DrainDragAxis(ref float accum, float step, Action<int> pan)
    {
        while (accum >= step) { pan(-1); accum -= step; }
        while (accum <= -step) { pan(1); accum += step; }
    }

    private void AddHeading(EntMut parent, string text) =>
        Node(parent)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 22f))
            .FontV(style.Fonts.Heading)
            .FontSizeV(16)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.ParchmentHeading)
            .TextV(text);

    private void AddLegendRow(EntMut parent, Vec4 swatch, string text)
    {
        Node(parent, out var row).SizeRelativeV((1f, 0f)).SizeV((0f, 16f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(7f);
        Node(row, out var box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero)
            .AlignmentV(Alignment.Vertical).SizeV((12f, 12f)).ColorV(swatch);
        ArenaRetroStyle.AddSolidBorder(box, ArenaRetroPalette.Black, 1.5f);
        Node(row).SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Body).FontSizeV(14)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.DarkInk).TextV(text);
    }

    private struct DragState
    {
        public bool IsActive;
        public Vec2 LastPos;
        public Vec2 Accum;
    }
}
