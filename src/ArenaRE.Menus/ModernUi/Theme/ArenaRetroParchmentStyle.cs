namespace ArenaRE;

/// <summary>
/// Illuminated parchment controls (buttons, tabs, list rows, footer keycaps, ruby-corner parchment frames)
/// and authentic 1994 Celtic gold filigree decorators for Modern UI windows.
/// </summary>
public class ArenaRetroParchmentStyle(
    ArenaRetroTextures textures,
    ArenaRetroSprites sprites,
    ArenaRetroFonts fonts,
    ModernMenuFocus focus)
{
    private const float PixelScale = 0.5f;

    private static readonly Vec4 ParchmentBtnTintIdle = new(0.86f, 0.80f, 0.70f, 1f);
    private static readonly Vec4 ParchmentBtnTintActive = new(1.14f, 1.04f, 0.80f, 1f);
    private static readonly Vec4 ParchmentRowTintIdle = new(0.83f, 0.78f, 0.69f, 1f);
    private static readonly Vec4 ParchmentRowTintActive = new(1.12f, 1.02f, 0.80f, 1f);

    /// <summary>Applies an illuminated weathered-parchment modal frame with crisp bevel and double sepia-crimson rules.</summary>
    public void ParchmentFrame(EntMut node)
    {
        node.Mutate()
            .TextureV(textures.Parchment)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .ColorV(ArenaRetroPalette.ParchmentBorder);
        ArenaRetroStyle.AddBevelFrame(node, ArenaRetroPalette.ParchmentBevelLight, ArenaRetroPalette.ParchmentBevelDark, 3f);
        AddInsetRuleFrame(node, ArenaRetroPalette.OrnateCrimsonLine, 7f, 2f);
    }

    /// <summary>Applies a warm ink-on-parchment interactive button (no clashing gray stone on scrolls).</summary>
    public void ParchmentButton(EntMut node, int staggerIndex, Func<bool> isPrimaryFocus, bool isDanger)
    {
        var offset = ComputeStagger(staggerIndex);
        node.Mutate()
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureV(textures.Parchment)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .TextureSubPositionV(offset)
            .TextureColorF(() => IsHighlighted(node, isPrimaryFocus) ? ParchmentBtnTintActive : ParchmentBtnTintIdle)
            .FontV(fonts.Heading)
            .FontSizeV(18)
            .TextAlignmentV(Alignment.Center)
            .TextColorF(() => ResolveParchmentInk(node, isPrimaryFocus, isDanger))
            .TextShadowOffsetV((1f, 1f))
            .TextShadowColorF(() => IsHighlighted(node, isPrimaryFocus)
                ? ArenaRetroPalette.PlaqueLight
                : ArenaRetroPalette.ParchmentBevelLight);
        ArenaRetroStyle.AddReactiveBevelFrame(
            node,
            () => IsHighlighted(node, isPrimaryFocus) ? ArenaRetroPalette.FocusGoldLight : ArenaRetroPalette.ParchmentBevelLight,
            () => IsHighlighted(node, isPrimaryFocus) ? ArenaRetroPalette.OrnateCrimsonLine : ArenaRetroPalette.ParchmentBevelDark,
            2.5f);
    }

    /// <summary>Applies a warm illuminated parchment tab (burnished gold parchment when active, recessed tan when idle).</summary>
    public void ParchmentTab(EntMut node, int staggerIndex, Func<bool> isActive)
    {
        var offset = ComputeStagger(staggerIndex);
        node.Mutate()
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureF(() => isActive() ? textures.GoldPlaque : textures.Parchment)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .TextureSubPositionV(offset)
            .TextureColorF(() => isActive()
                ? Vec4.One
                : (node.IsHoveredR ? ParchmentBtnTintActive : ParchmentBtnTintIdle))
            .FontV(fonts.Heading)
            .FontSizeV(17)
            .TextAlignmentV(Alignment.Center)
            .TextColorF(() => isActive() ? ArenaRetroPalette.ParchmentHeading : ArenaRetroPalette.DarkInk)
            .TextShadowOffsetV((1f, 1f))
            .TextShadowColorF(() => isActive() ? ArenaRetroPalette.PlaqueLight : ArenaRetroPalette.ParchmentBevelLight);
        ArenaRetroStyle.AddReactiveBevelFrame(
            node,
            () => isActive() ? ArenaRetroPalette.FocusGoldLight : ArenaRetroPalette.ParchmentBevelLight,
            () => isActive() ? ArenaRetroPalette.ParchmentBorder : ArenaRetroPalette.ParchmentBevelDark,
            2.5f);
    }

    /// <summary>Applies a warm ink-on-parchment selectable list row for Automap, Tamriel Travel, CharGen, and Spellmaker.</summary>
    public void ParchmentRow(EntMut node, int staggerIndex, Func<bool> isSelected)
    {
        var offset = ComputeStagger(staggerIndex);
        node.Mutate()
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureV(textures.Parchment)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .TextureSubPositionV(offset)
            .TextureColorF(() => IsHighlighted(node, isSelected) ? ParchmentRowTintActive : ParchmentRowTintIdle)
            .FontV(fonts.Body)
            .FontSizeV(18)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorF(() => IsHighlighted(node, isSelected) ? ArenaRetroPalette.ParchmentHeading : ArenaRetroPalette.DarkInk)
            .TextShadowOffsetV((1f, 1f))
            .TextShadowColorV(ArenaRetroPalette.ParchmentBevelLight);
        ArenaRetroStyle.AddReactiveSolidBorder(
            node,
            () => IsHighlighted(node, isSelected) ? ArenaRetroPalette.OrnateCrimsonLine : ArenaRetroPalette.ParchmentBorder,
            2f);
    }

    /// <summary>Applies a master-detail parchment row whose active selection stays distinct from pointer hover.</summary>
    public void ParchmentSelectionRow(EntMut node, int staggerIndex, Func<bool> isSelected)
    {
        var offset = ComputeStagger(staggerIndex);
        node.Mutate()
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureV(textures.Parchment)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .TextureSubPositionV(offset)
            .TextureColorF(() => isSelected() ? ParchmentRowTintActive : ParchmentRowTintIdle)
            .FontV(fonts.Body)
            .FontSizeV(18)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorF(() => isSelected() || (!focus.ShowFocusHighlight && node.IsHoveredR)
                ? ArenaRetroPalette.ParchmentHeading
                : ArenaRetroPalette.DarkInk)
            .TextShadowOffsetV((1f, 1f))
            .TextShadowColorV(ArenaRetroPalette.ParchmentBevelLight);
        ArenaRetroStyle.AddReactiveSolidBorder(
            node,
            () => isSelected()
                ? ArenaRetroPalette.OrnateCrimsonLine
                : (!focus.ShowFocusHighlight && node.IsHoveredR ? ArenaRetroPalette.ParchmentHeading : ArenaRetroPalette.ParchmentBorder),
            2f);
    }

    /// <summary>Applies the warm sepia-ink footer strip style for parchment scrolls.</summary>
    public void ParchmentFooterStrip(EntMut node)
    {
        node.Mutate()
            .ColorV(ArenaRetroPalette.ParchmentFooterFill);
        ArenaRetroStyle.AddSolidBorder(node, ArenaRetroPalette.ParchmentBorder, 2f);
    }

    /// <summary>Mounts a warm parchment-styled keyboard keycap prompt onto a parchment footer strip.</summary>
    public void AddParchmentKeycapPrompt(EntMut parent, string keyText, string label)
    {
        Node(parent, out var item)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 24f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(6f);
        {
            Node(item, out var cap)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .AlignmentV(Alignment.Vertical)
                .ColorV(ArenaRetroPalette.ParchmentKeyFill)
                .FontV(fonts.Glyph)
                .FontSizeV(12)
                .TextPaddingV((7f, 0f, 7f, 0f))
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.DarkInk)
                .TextV(keyText);
            ArenaRetroStyle.AddSolidBorder(cap, ArenaRetroPalette.ParchmentBorder, 1.5f);

            Node(item)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .AlignmentV(Alignment.Vertical)
                .FontV(fonts.Glyph)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.DarkInk)
                .TextV(label);
        }
    }

    /// <summary>Decorates a marble or teal window with Arena's authentic 1994 Celtic gold filigree strips and 4 gold corner gems.</summary>
    public void AddOrnateGoldFiligree(EntMut node)
    {
        AddFiligreeStripH(node, Alignment.Top | Alignment.Horizontal, (0f, 5f));
        AddFiligreeStripH(node, Alignment.Bottom | Alignment.Horizontal, (0f, -5f));
        AddFiligreeStripV(node, Alignment.Left | Alignment.Vertical, (5f, 0f));
        AddFiligreeStripV(node, Alignment.Right | Alignment.Vertical, (-5f, 0f));
        AddGoldCorner(node, 0, Alignment.Top | Alignment.Left, (1f, 1f));
        AddGoldCorner(node, 1, Alignment.Top | Alignment.Right, (-1f, 1f));
        AddGoldCorner(node, 2, Alignment.Bottom | Alignment.Left, (1f, -1f));
        AddGoldCorner(node, 3, Alignment.Bottom | Alignment.Right, (-1f, -1f));
    }

    private void AddFiligreeStripH(EntMut node, Alignment align, Vec2 offset) =>
        Node(node)
            .IsFloatingV(true)
            .IsPostSizedV(true)
            .AlignmentV(align)
            .OffsetV(offset)
            .SizeRelativeV((1f, 0f))
            .SizeV((-50f, 14f))
            .TextureF(() => sprites.GoldFiligreeH)
            .TextureSubSizeRelativeV((PixelScale, 0f))
            .TextureSubSizeV((0f, 7f));

    private void AddFiligreeStripV(EntMut node, Alignment align, Vec2 offset) =>
        Node(node)
            .IsFloatingV(true)
            .IsPostSizedV(true)
            .AlignmentV(align)
            .OffsetV(offset)
            .SizeRelativeV((0f, 1f))
            .SizeV((14f, -50f))
            .TextureF(() => sprites.GoldFiligreeV)
            .TextureSubSizeRelativeV((0f, PixelScale))
            .TextureSubSizeV((7f, 0f));

    private void AddGoldCorner(EntMut node, int corner, Alignment align, Vec2 offset) =>
        Node(node)
            .IsFloatingV(true)
            .IsPostSizedV(true)
            .AlignmentV(align)
            .OffsetV(offset)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((24f, 24f))
            .TextureF(() => sprites.GetGoldCorner(corner));

    private static void AddInsetRuleFrame(EntMut node, Vec4 color, float inset, float thickness)
    {
        var shrink = -inset * 2f;
        AddInsetEdge(node, Alignment.Top | Alignment.Horizontal, (0f, inset), (1f, 0f), (shrink, thickness), color);
        AddInsetEdge(node, Alignment.Bottom | Alignment.Horizontal, (0f, -inset), (1f, 0f), (shrink, thickness), color);
        AddInsetEdge(node, Alignment.Left | Alignment.Vertical, (inset, 0f), (0f, 1f), (thickness, shrink), color);
        AddInsetEdge(node, Alignment.Right | Alignment.Vertical, (-inset, 0f), (0f, 1f), (thickness, shrink), color);
    }

    private static void AddInsetEdge(EntMut node, Alignment align, Vec2 offset, Vec2 relSize, Vec2 size, Vec4 color) =>
        Node(node)
            .IsFloatingV(true)
            .IsPostSizedV(true)
            .AlignmentV(align)
            .OffsetV(offset)
            .SizeRelativeV(relSize)
            .SizeV(size)
            .ColorV(color);

    private bool IsHighlighted(EntMut node, Func<bool> externalHighlight) =>
        focus.ShowFocusHighlight ? externalHighlight() : node.IsHoveredR;

    private Vec4 ResolveParchmentInk(EntMut node, Func<bool> externalHighlight, bool isDanger)
    {
        if (isDanger)
            return ArenaRetroPalette.ParchmentDangerInk;

        return IsHighlighted(node, externalHighlight) ? ArenaRetroPalette.ParchmentHeading : ArenaRetroPalette.DarkInk;
    }

    private static Vec2 ComputeStagger(int index) =>
        new((index * 73) % ArenaRetroTextures.TileSize, (index * 47) % ArenaRetroTextures.TileSize);
}
