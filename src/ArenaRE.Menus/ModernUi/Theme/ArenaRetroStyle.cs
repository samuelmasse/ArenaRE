namespace ArenaRE;

/// <summary>
/// Crisp 1994 retro 2D AlvorKit UI style toolkit (hard-edged pixel bevels, solid black outlines,
/// seamless staggered stone/marble/parchment textures, hammered gold active tabs, zero blurry shadows or glossy fades).
/// </summary>
[App]
public class ArenaRetroStyle(
    ArenaRetroTextures textures,
    ArenaRetroSprites sprites,
    ArenaRetroFonts fonts,
    ModernMenuFocus focus)
{
    private const float PixelScale = 0.5f;

    private readonly ArenaRetroParchmentStyle parchment = new(textures, sprites, fonts, focus);

    /// <summary>Gets the shared retro typography service.</summary>
    public ArenaRetroFonts Fonts => fonts;
    /// <summary>Gets the shared seamless procedural texture service.</summary>
    public ArenaRetroTextures Textures => textures;
    /// <summary>Gets the unpacked classic BSA sprite service.</summary>
    public ArenaRetroSprites Sprites => sprites;
    /// <summary>Gets the illuminated parchment controls and ornate Celtic gold filigree decorator helper.</summary>
    public ArenaRetroParchmentStyle Parchment => parchment;
    /// <summary>Gets whether keyboard or gamepad focus highlights should render instead of pointer hover.</summary>
    public bool ShowFocusHighlight => focus.ShowFocusHighlight;

    /// <summary>Applies an ornate dark-indigo or teal marble window framed with 1994 Celtic gold filigree and gold corners.</summary>
    public void OrnateMarbleWindow(EntMut node, bool tealVariant = false)
    {
        if (tealVariant)
            TealPanel(node);
        else MarbleSlab(node);

        parchment.AddOrnateGoldFiligree(node);
    }

    /// <summary>Applies the OP.IMG dark blue-charcoal granite slab style with hard 2D bevel and optional gold corner rivets.</summary>
    public void GranitePanel(EntMut node, bool addRivets)
    {
        node.Mutate()
            .TextureV(textures.OpGranite)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .ColorV(ArenaRetroPalette.Black);
        AddBevelFrame(node, ArenaRetroPalette.GraniteLight, ArenaRetroPalette.GraniteDark, 3f);

        if (addRivets)
            AddCornerRivets(node);
    }

    /// <summary>Applies the MarbleTiles dark-indigo veined marble slab style with crisp 2D bevel.</summary>
    public void MarbleSlab(EntMut node)
    {
        node.Mutate()
            .TextureV(textures.IndigoMarble)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .ColorV(ArenaRetroPalette.Black);
        AddBevelFrame(node, ArenaRetroPalette.MarbleLight, ArenaRetroPalette.MarbleDark, 3f);
    }

    /// <summary>Applies the CHARBK seamless dark teal marble style for Character Sheet stats.</summary>
    public void TealPanel(EntMut node)
    {
        node.Mutate()
            .TextureV(textures.TealMarble)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .ColorV(ArenaRetroPalette.Black);
        AddBevelFrame(node, ArenaRetroPalette.TealLight, ArenaRetroPalette.TealDark, 3f);
    }

    /// <summary>Applies the coarse dark dungeon stone panel style for Character Sheet inventory.</summary>
    public void InvStonePanel(EntMut node)
    {
        node.Mutate()
            .TextureV(textures.InvDarkStone)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .ColorV(ArenaRetroPalette.Black);
        AddBevelFrame(node, ArenaRetroPalette.SlateLight, ArenaRetroPalette.SlateDark, 3f);
    }

    /// <summary>Applies the weathered seamless scroll parchment body style.</summary>
    public void ParchmentPanel(EntMut node)
    {
        node.Mutate()
            .TextureV(textures.Parchment)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .ColorV(ArenaRetroPalette.ParchmentBorder);
    }

    /// <summary>Applies the hammered retro gold signboard style for shops and taverns.</summary>
    public void ShopSignboard(EntMut node)
    {
        node.Mutate()
            .TextureV(textures.GoldPlaque)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .FontV(fonts.Signboard)
            .FontSizeV(34)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.DarkInk)
            .TextShadowOffsetV((1f, 1f))
            .TextShadowColorV(ArenaRetroPalette.PlaqueLight);
        AddBevelFrame(node, ArenaRetroPalette.PlaqueLight, ArenaRetroPalette.PlaqueDark, 4f);
    }

    /// <summary>Applies an interactive chiseled slate stone button with staggered crop and crisp gold focus border.</summary>
    public void StoneButton(EntMut node, int staggerIndex, Func<bool> isPrimaryFocus, bool isDanger)
    {
        var offset = ComputeStaggerOffset(staggerIndex);
        node.Mutate()
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureF(() => IsHighlighted(node, isPrimaryFocus) ? textures.BtnGoldSelected : textures.BtnSlate)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .TextureSubPositionV(offset)
            .FontV(fonts.Heading)
            .FontSizeV(19)
            .TextAlignmentV(Alignment.Center)
            .TextColorF(() => ResolveButtonTextColor(node, isPrimaryFocus, isDanger))
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black);
        AddReactiveBevelFrame(
            node,
            () => IsHighlighted(node, isPrimaryFocus) ? ArenaRetroPalette.FocusGoldLight : ArenaRetroPalette.SlateLight,
            () => IsHighlighted(node, isPrimaryFocus) ? ArenaRetroPalette.FocusGoldDark : ArenaRetroPalette.SlateDark,
            3f);
    }

    /// <summary>Applies an interactive beveled dark-indigo marble choice row (Shops and NPC Dialogue).</summary>
    public void MarbleRow(EntMut node, int staggerIndex, Func<bool> isSelected)
    {
        var offset = ComputeStaggerOffset(staggerIndex);
        node.Mutate()
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureF(() => IsHighlighted(node, isSelected) ? textures.BtnGoldSelected : textures.IndigoMarble)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .TextureSubPositionV(offset)
            .FontV(fonts.Body)
            .FontSizeV(21)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorF(() => IsHighlighted(node, isSelected) ? ArenaRetroPalette.FocusText : ArenaRetroPalette.GoldText)
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black);
        AddReactiveBevelFrame(
            node,
            () => IsHighlighted(node, isSelected) ? ArenaRetroPalette.FocusGoldLight : ArenaRetroPalette.MarbleLight,
            () => IsHighlighted(node, isSelected) ? ArenaRetroPalette.FocusGoldDark : ArenaRetroPalette.MarbleDark,
            3f);
    }

    /// <summary>Applies the unified hammered-gold active tab or chiseled slate idle tab style.</summary>
    public void RetroTab(EntMut node, int staggerIndex, Func<bool> isActive)
    {
        var offset = ComputeStaggerOffset(staggerIndex);
        node.Mutate()
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextureF(() => isActive() ? textures.GoldPlaque : textures.BtnSlate)
            .TextureSubSizeRelativeV((PixelScale, PixelScale))
            .TextureSubPositionV(offset)
            .FontV(fonts.Heading)
            .FontSizeV(17)
            .TextAlignmentV(Alignment.Center)
            .TextColorF(() => isActive()
                ? ArenaRetroPalette.DarkInk
                : (node.IsHoveredR ? ArenaRetroPalette.FocusText : ArenaRetroPalette.MutedGold))
            .TextShadowOffsetF(() => isActive() ? (1f, 1f) : (2f, 2f))
            .TextShadowColorF(() => isActive() ? ArenaRetroPalette.PlaqueLight : ArenaRetroPalette.Black);
        AddReactiveBevelFrame(
            node,
            () => isActive() ? ArenaRetroPalette.PlaqueLight : ArenaRetroPalette.SlateLight,
            () => isActive() ? ArenaRetroPalette.PlaqueDark : ArenaRetroPalette.SlateDark,
            3f);
    }

    /// <summary>Applies the recessed solid-black box with classic crisp gold border (nameplate, values, save slots).</summary>
    public void GoldFramedBox(EntMut node, Func<bool> isHighlighted) =>
        GoldFramedBox(node, isHighlighted, () => false);

    /// <summary>Applies a recessed black box with gold fill when selected and bright gold border on hover.</summary>
    public void GoldFramedBox(EntMut node, Func<bool> isSelected, Func<bool> isHovered)
    {
        node.Mutate()
            .ColorF(() => isSelected() ? Vec4.Zero : ArenaRetroPalette.RecessedBlack)
            .TextureF(() => isSelected() ? textures.BtnGoldSelected : null)
            .TextureSubSizeRelativeV((PixelScale, PixelScale));
        AddReactiveSolidBorder(
            node,
            () => isSelected() || isHovered() ? ArenaRetroPalette.FocusGoldLight : ArenaRetroPalette.SlotGoldBorder,
            2f);
    }

    /// <summary>Mounts a crisp flat 2D keyboard keycap badge paired with an action caption (KBM mode only).</summary>
    public void AddKeycapPrompt(EntMut parent, string keyText, string label)
    {
        Node(parent, out var item)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 26f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(7f);
        AddKeycap(item, keyText);
        Node(item)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, 24f))
            .AlignmentV(Alignment.Vertical)
            .FontV(fonts.Glyph)
            .FontSizeV(15)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.FocusText)
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black)
            .TextV(label);
    }

    /// <summary>Mounts a crisp flat 2D keyboard keycap badge (KBM mode only).</summary>
    public void AddKeycap(EntMut parent, string keyText)
    {
        Node(parent, out var cap)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, 24f))
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .FontV(fonts.Glyph)
            .FontSizeV(13)
            .TextPaddingV((8f, 0f, 8f, 0f))
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.FocusText)
            .TextV(keyText);
        AddSolidBorder(cap, ArenaRetroPalette.SlotGoldBorder, 2f);
    }

    /// <summary>Mounts a crisp flat 2D gamepad button glyph badge with an optional action caption.</summary>
    public void AddGamepadPrompt(EntMut parent, string glyph, Vec4 fillColor, Vec4 textColor, string label)
    {
        Node(parent, out var item)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 26f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(7f);
        {
            Node(item, out var badge)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .AlignmentV(Alignment.Vertical)
                .ColorV(fillColor)
                .FontV(fonts.Glyph)
                .FontSizeV(13)
                .TextPaddingV((8f, 0f, 8f, 0f))
                .TextAlignmentV(Alignment.Center)
                .TextColorV(textColor)
                .TextV(glyph);
            AddSolidBorder(badge, ArenaRetroPalette.Black, 2f);

            if (!string.IsNullOrEmpty(label))
            {
                Node(item)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeTextRelativeV((1f, 0f))
                    .SizeV((0f, 24f))
                    .AlignmentV(Alignment.Vertical)
                    .FontV(fonts.Glyph)
                    .FontSizeV(15)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.FocusText)
                    .TextShadowOffsetV((2f, 2f))
                    .TextShadowColorV(ArenaRetroPalette.Black)
                    .TextV(label);
            }
        }
    }

    /// <summary>Adds hard 2D top/left highlight and bottom/right shadow bevel borders with a 1px black outer frame.</summary>
    public static void AddBevelFrame(EntMut node, Vec4 light, Vec4 dark, float thickness)
    {
        AddEdgeRule(node, Alignment.Top, (1f, 0f), (0f, thickness), light);
        AddEdgeRule(node, Alignment.Left, (0f, 1f), (thickness, 0f), light);
        AddEdgeRule(node, Alignment.Bottom, (1f, 0f), (0f, thickness), dark);
        AddEdgeRule(node, Alignment.Right, (0f, 1f), (thickness, 0f), dark);
        AddSolidBorder(node, ArenaRetroPalette.Black, 1f);
    }

    /// <summary>Adds a reactive 2D bevel frame whose light and dark colors track focus/hover state.</summary>
    public static void AddReactiveBevelFrame(EntMut node, Func<Vec4> light, Func<Vec4> dark, float thickness)
    {
        AddReactiveEdgeRule(node, Alignment.Top, (1f, 0f), (0f, thickness), light);
        AddReactiveEdgeRule(node, Alignment.Left, (0f, 1f), (thickness, 0f), light);
        AddReactiveEdgeRule(node, Alignment.Bottom, (1f, 0f), (0f, thickness), dark);
        AddReactiveEdgeRule(node, Alignment.Right, (0f, 1f), (thickness, 0f), dark);
        AddSolidBorder(node, ArenaRetroPalette.Black, 1f);
    }

    /// <summary>Adds a crisp solid-color 2D frame around all four edges of <paramref name="node"/>.</summary>
    public static void AddSolidBorder(EntMut node, Vec4 color, float thickness)
    {
        AddEdgeRule(node, Alignment.Top, (1f, 0f), (0f, thickness), color);
        AddEdgeRule(node, Alignment.Bottom, (1f, 0f), (0f, thickness), color);
        AddEdgeRule(node, Alignment.Left, (0f, 1f), (thickness, 0f), color);
        AddEdgeRule(node, Alignment.Right, (0f, 1f), (thickness, 0f), color);
    }

    /// <summary>Adds a reactive solid-color 2D border around all four edges of <paramref name="node"/>.</summary>
    public static void AddReactiveSolidBorder(EntMut node, Func<Vec4> color, float thickness)
    {
        AddReactiveEdgeRule(node, Alignment.Top, (1f, 0f), (0f, thickness), color);
        AddReactiveEdgeRule(node, Alignment.Bottom, (1f, 0f), (0f, thickness), color);
        AddReactiveEdgeRule(node, Alignment.Left, (0f, 1f), (thickness, 0f), color);
        AddReactiveEdgeRule(node, Alignment.Right, (0f, 1f), (thickness, 0f), color);
    }

    private void AddCornerRivets(EntMut node)
    {
        AddRivet(node, 0, Alignment.Top | Alignment.Left, (4f, 4f));
        AddRivet(node, 1, Alignment.Top | Alignment.Right, (-4f, 4f));
        AddRivet(node, 2, Alignment.Bottom | Alignment.Left, (4f, -4f));
        AddRivet(node, 3, Alignment.Bottom | Alignment.Right, (-4f, -4f));
    }

    private void AddRivet(EntMut node, int corner, Alignment alignment, Vec2 offset) =>
        Node(node).IsFloatingV(true).IsPostSizedV(true).AlignmentV(alignment).OffsetV(offset)
            .SizeRelativeV(Vec2.Zero).SizeV((14f, 14f)).TextureF(() => sprites.GetRivet(corner));

    /// <summary>Returns whether <paramref name="node"/> should highlight from active focus nav or pointer hover.</summary>
    public bool IsHighlighted(EntMut node, Func<bool> externalHighlight) =>
        focus.ShowFocusHighlight ? externalHighlight() : node.IsHoveredR;

    private Vec4 ResolveButtonTextColor(EntMut node, Func<bool> externalHighlight, bool isDanger) =>
        IsHighlighted(node, externalHighlight)
            ? ArenaRetroPalette.FocusText
            : (isDanger ? ArenaRetroPalette.DangerRed : ArenaRetroPalette.GoldText);

    private static Vec2 ComputeStaggerOffset(int index) =>
        new((index * 73) % ArenaRetroTextures.TileSize, (index * 47) % ArenaRetroTextures.TileSize);

    private static void AddEdgeRule(EntMut node, Alignment align, Vec2 relSize, Vec2 size, Vec4 color) =>
        Node(node).IsFloatingV(true).IsPostSizedV(true).AlignmentV(align).SizeRelativeV(relSize).SizeV(size).ColorV(color);

    private static void AddReactiveEdgeRule(EntMut node, Alignment align, Vec2 relSize, Vec2 size, Func<Vec4> color) =>
        Node(node).IsFloatingV(true).IsPostSizedV(true).AlignmentV(align).SizeRelativeV(relSize).SizeV(size).ColorF(color);
}
