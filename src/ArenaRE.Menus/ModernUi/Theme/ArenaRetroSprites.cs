namespace ArenaRE;

/// <summary>
/// Unpacks classic Arena BSA graphics (HUD buttons, rivets, stone ARENA logo, gold volume triangles,
/// and wooden scroll rollers) into crisp nearest-filtered <see cref="Texture2D"/> sprites for Modern UI.
/// </summary>
[App]
public class ArenaRetroSprites(AppAssetCache assets, IGraphics2DBackend graphics) : IDisposable
{
    /// <summary>Number of classic HUD action buttons unpacked from <c>P1.IMG</c>.</summary>
    public const int HudButtonCount = 8;

    private static readonly Box2i[] HudButtonRects =
    [
        new(new(90, 6), new(115, 24)),
        new(new(119, 6), new(144, 24)),
        new(new(148, 6), new(173, 24)),
        new(new(177, 6), new(202, 24)),
        new(new(90, 30), new(115, 48)),
        new(new(119, 30), new(144, 48)),
        new(new(148, 30), new(173, 48)),
        new(new(177, 30), new(202, 48)),
    ];

    private SpriteBank bank;
    private ScrollRollerBank rollers;
    private ArenaRetroOrnamentBank ornaments;

    /// <summary>Gets the classic carved stone ARENA logo unpacked from <c>OP.IMG</c>.</summary>
    public Texture2D? ArenaLogo => EnsureLoaded().ArenaLogo;

    /// <summary>Gets the masked gold up-arrow stepper triangle unpacked from <c>OP.IMG</c>.</summary>
    public Texture2D? GoldTriangleUp => EnsureLoaded().GoldTriUp;

    /// <summary>Gets the masked gold down-arrow stepper triangle unpacked from <c>OP.IMG</c>.</summary>
    public Texture2D? GoldTriangleDown => EnsureLoaded().GoldTriDown;

    /// <summary>Gets the top wooden scroll roller unpacked from <c>AUTOMAP.IMG</c>.</summary>
    public Texture2D? ScrollRollerTop
    {
        get { EnsureLoaded(); return rollers.ScrollTop; }
    }

    /// <summary>Gets the bottom wooden scroll roller unpacked from <c>AUTOMAP.IMG</c>.</summary>
    public Texture2D? ScrollRollerBottom
    {
        get { EnsureLoaded(); return rollers.ScrollBottom; }
    }

    /// <summary>Gets the inked N/W/E/S compass rose unpacked from <c>AUTOMAP.IMG</c>.</summary>
    public Texture2D? AutomapCompass
    {
        get { EnsureLoaded(); return ornaments.AutomapCompass; }
    }

    /// <summary>Gets the repeating horizontal gold Celtic filigree strip unpacked from <c>POPUP3.IMG</c>.</summary>
    public Texture2D? GoldFiligreeH
    {
        get { EnsureLoaded(); return ornaments.GoldFiligreeH; }
    }

    /// <summary>Gets the repeating vertical gold Celtic filigree strip rotated from <c>POPUP3.IMG</c>.</summary>
    public Texture2D? GoldFiligreeV
    {
        get { EnsureLoaded(); return ornaments.GoldFiligreeV; }
    }

    /// <summary>Gets the seamless text-free <c>MENU.IMG</c> parchment scroll with intact baroque ruby-and-vine frame.</summary>
    public Texture2D? MenuBlankScroll
    {
        get { EnsureLoaded(); return ornaments.MenuBlankScroll; }
    }

    /// <summary>Gets the pixel-clean soft-alpha calligraphic flourish unpacked from <c>MENU.IMG</c>.</summary>
    public Texture2D? ScrollFlourish
    {
        get { EnsureLoaded(); return ornaments.ScrollFlourish; }
    }

    /// <summary>Gets one of the 4 beveled gold corner gem triangles (0=TL, 1=TR, 2=BL, 3=BR).</summary>
    public Texture2D? GetGoldCorner(int cornerIndex)
    {
        EnsureLoaded();
        var corners = ornaments.GoldCorners;
        return corners != null && (uint)cornerIndex < (uint)corners.Length ? corners[cornerIndex] : null;
    }

    /// <summary>Gets one of the 4 gold corner rivet textures (0=TL, 1=TR, 2=BL, 3=BR).</summary>
    public Texture2D? GetRivet(int cornerIndex)
    {
        var rivets = EnsureLoaded().Rivets;
        return rivets != null && (uint)cornerIndex < (uint)rivets.Length ? rivets[cornerIndex] : null;
    }

    /// <summary>Gets one of the 8 HUD button textures (0=Weapon..7=Camp), using <c>NOSPELL.IMG</c> for non-casters.</summary>
    public Texture2D? GetHudButton(int buttonIndex, bool canCastSpells)
    {
        ref var b = ref EnsureLoaded();

        if (buttonIndex == 4 && !canCastSpells && b.NoSpellButton != null)
            return b.NoSpellButton;

        return b.HudButtons != null && (uint)buttonIndex < (uint)b.HudButtons.Length ? b.HudButtons[buttonIndex] : null;
    }

    /// <summary>Converts a 6-bit VGA RGB triplet palette to 256 packed RGBA8 entries.</summary>
    public static void UnpackPalette(ArenaPalette palette, Span<Vec4u8> dst256)
    {
        var rgb6 = palette.Rgb6;

        for (var i = 0; i < ArenaPalette.ColorCount; i++)
        {
            var off = i * 3;
            var r = (byte)((rgb6[off] << 2) | (rgb6[off] >> 4));
            var g = (byte)((rgb6[off + 1] << 2) | (rgb6[off + 1] >> 4));
            var b = (byte)((rgb6[off + 2] << 2) | (rgb6[off + 2] >> 4));
            dst256[i] = new(r, g, b, 255);
        }
    }

    /// <summary>Releases all unpacked GPU sprite textures cleanly.</summary>
    public void Dispose()
    {
        if (!bank.Initialized)
            return;

        DisposeArray(bank.HudButtons);
        DisposeArray(bank.Rivets);
        bank.NoSpellButton?.Dispose();
        bank.ArenaLogo?.Dispose();
        bank.GoldTriUp?.Dispose();
        bank.GoldTriDown?.Dispose();
        rollers.ScrollTop?.Dispose();
        rollers.ScrollBottom?.Dispose();
        ArenaRetroOrnamentLoader.DisposeAll(ref ornaments);
        bank = default;
        rollers = default;
    }

    private ref SpriteBank EnsureLoaded()
    {
        if (bank.Initialized)
            return ref bank;

        var worldPal = assets.WorldPalette;

        if (worldPal == null)
            return ref bank;

        Span<Vec4u8> worldRgba = stackalloc Vec4u8[ArenaPalette.ColorCount];
        UnpackPalette(worldPal, worldRgba);

        UnpackHudButtons(worldRgba);
        UnpackOptionsSprites(worldRgba);
        UnpackScrollRollers(worldRgba);
        ArenaRetroOrnamentLoader.UnpackAll(assets, graphics, worldRgba, ref ornaments);
        bank.Initialized = true;
        return ref bank;
    }

    private void UnpackHudButtons(ReadOnlySpan<Vec4u8> worldRgba)
    {
        var p1 = assets.TryGetImage("P1.IMG");

        if (p1 == null)
            return;

        bank.HudButtons = new Texture2D?[HudButtonCount];

        for (var i = 0; i < HudButtonCount; i++)
            bank.HudButtons[i] = CropImage(p1, worldRgba, HudButtonRects[i], false, false);

        var noSpell = assets.TryGetImage("NOSPELL.IMG");

        if (noSpell != null)
            bank.NoSpellButton = CropImage(noSpell, worldRgba, new(Vec2i.Zero, noSpell.Size - Vec2i.One), false, false);
    }

    private void UnpackOptionsSprites(ReadOnlySpan<Vec4u8> worldRgba)
    {
        var op = assets.TryGetImage("OP.IMG");

        if (op == null)
            return;

        Span<Vec4u8> pal = stackalloc Vec4u8[ArenaPalette.ColorCount];

        if (op.Palette != null)
            UnpackPalette(op.Palette, pal);
        else worldRgba.CopyTo(pal);

        bank.ArenaLogo = CropImage(op, pal, new(new(22, 4), new(297, 68)), false, false);
        bank.GoldTriUp = CropImage(op, pal, new(new(45, 79), new(62, 87)), false, true);
        bank.GoldTriDown = CropImage(op, pal, new(new(45, 104), new(62, 111)), false, true);
        bank.Rivets =
        [
            CropImage(op, pal, new(new(2, 2), new(8, 8)), false, true),
            CropImage(op, pal, new(new(311, 2), new(317, 8)), false, true),
            CropImage(op, pal, new(new(2, 66), new(8, 72)), false, true),
            CropImage(op, pal, new(new(311, 66), new(317, 72)), false, true),
        ];
    }

    private void UnpackScrollRollers(ReadOnlySpan<Vec4u8> worldRgba)
    {
        var auto = assets.TryGetImage("AUTOMAP.IMG");

        if (auto == null)
            return;

        Span<Vec4u8> pal = stackalloc Vec4u8[ArenaPalette.ColorCount];

        if (auto.Palette != null)
            UnpackPalette(auto.Palette, pal);
        else worldRgba.CopyTo(pal);

        rollers.ScrollTop = CropImage(auto, pal, new(new(0, 0), new(319, 13)), false, false);
        rollers.ScrollBottom = CropImage(auto, pal, new(new(0, 186), new(319, 199)), false, false);
    }

    private Texture2D? CropImage(
        ImgGraphic src,
        ReadOnlySpan<Vec4u8> palette,
        Box2i rect,
        bool zeroTransparent,
        bool keepWarmGoldOnly)
    {
        var minX = Math.Clamp(rect.Min.X, 0, Math.Max(0, src.Size.X - 1));
        var minY = Math.Clamp(rect.Min.Y, 0, Math.Max(0, src.Size.Y - 1));
        var maxX = Math.Clamp(rect.Max.X, minX, Math.Max(0, src.Size.X - 1));
        var maxY = Math.Clamp(rect.Max.Y, minY, Math.Max(0, src.Size.Y - 1));
        var w = maxX - minX + 1;
        var h = maxY - minY + 1;

        if (w <= 0 || h <= 0)
            return null;

        var pixels = new Vec4u8[w * h];
        var srcPixels = src.Pixels;

        for (var y = 0; y < h; y++)
        {
            var srcRow = (minY + y) * src.Size.X + minX;
            var dstRow = y * w;

            for (var x = 0; x < w; x++)
            {
                var idx = srcPixels[srcRow + x];

                if (zeroTransparent && idx == 0)
                    continue;

                var c = palette[idx];

                if (keepWarmGoldOnly && (c.X - c.Z <= 22 || c.X <= 65))
                    continue;

                pixels[dstRow + x] = c;
            }
        }

        return new(graphics, ((uint)w, (uint)h))
        {
            Pixels = pixels,
            MagFilter = TextureFilter.Nearest,
            MinFilter = TextureFilter.Nearest,
            WrapS = TextureWrap.ClampToEdge,
            WrapT = TextureWrap.ClampToEdge,
        };
    }

    private static void DisposeArray(Texture2D?[]? items)
    {
        if (items == null)
            return;

        for (var i = 0; i < items.Length; i++)
            items[i]?.Dispose();
    }

    private struct SpriteBank
    {
        public Texture2D?[]? HudButtons;
        public Texture2D?[]? Rivets;
        public Texture2D? NoSpellButton;
        public Texture2D? ArenaLogo;
        public Texture2D? GoldTriUp;
        public Texture2D? GoldTriDown;
        public bool Initialized;
    }

    private struct ScrollRollerBank
    {
        public Texture2D? ScrollTop;
        public Texture2D? ScrollBottom;
    }
}
