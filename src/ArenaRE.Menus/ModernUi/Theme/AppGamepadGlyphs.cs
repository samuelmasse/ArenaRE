namespace ArenaRE;

/// <summary>
/// Generates crisp 16x16 procedural pixel-art gamepad button icons (PlayStation shapes and Generic 4-dot positional diamonds)
/// and maps canonical Xbox prompt tokens dynamically to Xbox, PlayStation, Nintendo, and Generic styles.
/// </summary>
[App]
public class AppGamepadGlyphs(IGraphics2DBackend graphics) : IDisposable
{
    private const int Size = 16;

    private static readonly Vec4 PsDarkFill = new(0.133f, 0.145f, 0.192f, 1f);
    private static readonly Vec4 NinDarkFill = new(0.176f, 0.192f, 0.239f, 1f);
    private static readonly Vec4 GenDarkFill = new(0.118f, 0.129f, 0.169f, 1f);

    private static readonly Vec4u8 PsCrossColor = new(106, 166, 255, 255);
    private static readonly Vec4u8 PsCircleColor = new(240, 90, 90, 255);
    private static readonly Vec4u8 PsSquareColor = new(235, 122, 184, 255);
    private static readonly Vec4u8 PsTriangleColor = new(66, 212, 165, 255);
    private static readonly Vec4u8 DotLitColor = new(242, 210, 92, 255);
    private static readonly Vec4u8 DotDimColor = new(96, 106, 130, 255);

    private static readonly string[] PsCrossBitmap =
    [
        "................",
        "................",
        "..###......###..",
        "..####....####..",
        "...####..####...",
        "....########....",
        ".....######.....",
        "......####......",
        "......####......",
        ".....######.....",
        "....########....",
        "...####..####...",
        "..####....####..",
        "..###......###..",
        "................",
        "................",
    ];

    private static readonly string[] PsCircleBitmap =
    [
        "................",
        ".....######.....",
        "...##########...",
        "..####....####..",
        "..###......###..",
        ".###........###.",
        ".##..........##.",
        ".##..........##.",
        ".##..........##.",
        ".##..........##.",
        ".###........###.",
        "..###......###..",
        "..####....####..",
        "...##########...",
        ".....######.....",
        "................",
    ];

    private static readonly string[] PsSquareBitmap =
    [
        "................",
        "................",
        "..############..",
        "..############..",
        "..##........##..",
        "..##........##..",
        "..##........##..",
        "..##........##..",
        "..##........##..",
        "..##........##..",
        "..##........##..",
        "..##........##..",
        "..############..",
        "..############..",
        "................",
        "................",
    ];

    private static readonly string[] PsTriangleBitmap =
    [
        "................",
        ".......##.......",
        "......####......",
        ".....##..##.....",
        ".....##..##.....",
        "....##....##....",
        "....##....##....",
        "...##......##...",
        "...##......##...",
        "..##........##..",
        "..##........##..",
        ".##..........##.",
        ".##############.",
        ".##############.",
        "................",
        "................",
    ];

    private GlyphBank bank;

    /// <summary>Resolves a canonical Xbox prompt token into its live icon or text badge specification.</summary>
    public GamepadBadgeVisual ResolvePrompt(string canonical, GamepadGlyphStyle style, Vec4 fallbackFill, Vec4 fallbackText) =>
        AppGamepadPromptMapper.ResolvePrompt(this, canonical, style, fallbackFill, fallbackText);

    /// <summary>Mounts reactive text/icon gamepad badge children under <paramref name="item"/>.</summary>
    public void AddDynamicPromptBadges(
        EntMut item, Font glyphFont, Func<GamepadGlyphStyle> readStyle, string canonical, Vec4 fill, Vec4 textColor)
    {
        Node(item, out var textBadge)
            .IsDisabledF(() => ResolvePrompt(canonical, readStyle(), fill, textColor).Icon != null)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, 24f))
            .AlignmentV(Alignment.Vertical)
            .ColorF(() => ResolvePrompt(canonical, readStyle(), fill, textColor).Fill)
            .FontV(glyphFont)
            .FontSizeV(13)
            .TextPaddingV((8f, 0f, 8f, 0f))
            .TextAlignmentV(Alignment.Center)
            .TextColorF(() => ResolvePrompt(canonical, readStyle(), fill, textColor).TextColor)
            .TextF(() => ResolvePrompt(canonical, readStyle(), fill, textColor).Text);
        ArenaRetroStyle.AddSolidBorder(textBadge, ArenaRetroPalette.Black, 2f);

        Node(item, out var iconBadge)
            .IsDisabledF(() => ResolvePrompt(canonical, readStyle(), fill, textColor).Icon == null)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((26f, 24f))
            .AlignmentV(Alignment.Vertical)
            .ColorF(() => ResolvePrompt(canonical, readStyle(), fill, textColor).Fill);
        ArenaRetroStyle.AddSolidBorder(iconBadge, ArenaRetroPalette.Black, 2f);
        Node(iconBadge)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((15f, 15f))
            .TextureF(() => ResolvePrompt(canonical, readStyle(), fill, textColor).Icon);
    }

    /// <summary>Resolves a single physical face button (<c>A/B/X/Y</c>) into its live icon or text badge visual.</summary>
    public GamepadBadgeVisual ResolveFaceButton(GamepadButtons button, GamepadGlyphStyle style)
    {
        ref var b = ref EnsureLoaded();

        if (style == GamepadGlyphStyle.PlayStation)
        {
            var icon = button switch
            {
                GamepadButtons.A => b.PsCross,
                GamepadButtons.B => b.PsCircle,
                GamepadButtons.X => b.PsSquare,
                _ => b.PsTriangle,
            };
            return new(icon, string.Empty, PsDarkFill, Vec4.One);
        }

        if (style == GamepadGlyphStyle.Generic)
        {
            var icon = button switch
            {
                GamepadButtons.A => b.GenSouth,
                GamepadButtons.B => b.GenEast,
                GamepadButtons.X => b.GenWest,
                _ => b.GenNorth,
            };
            return new(icon, string.Empty, GenDarkFill, Vec4.One);
        }

        if (style == GamepadGlyphStyle.Nintendo)
        {
            var label = button switch
            {
                GamepadButtons.A => "B",
                GamepadButtons.B => "A",
                GamepadButtons.X => "Y",
                _ => "X",
            };
            return new(null, label, NinDarkFill, Vec4.One);
        }

        return button switch
        {
            GamepadButtons.A => new(null, "A", ArenaRetroPalette.PadAGreen, Vec4.One),
            GamepadButtons.B => new(null, "B", ArenaRetroPalette.PadBRed, Vec4.One),
            GamepadButtons.X => new(null, "X", ArenaRetroPalette.PadXBlue, Vec4.One),
            _ => new(null, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk),
        };
    }

    /// <summary>Formats a concise back-button label matching the active navigation device and glyph style.</summary>
    public static string FormatBackButton(bool isGamepad, GamepadGlyphStyle style) =>
        AppGamepadPromptMapper.FormatBackButton(isGamepad, style);

    /// <summary>Formats a concise cancel/back key label for capture and reset prompts.</summary>
    public static string FormatBackToken(GamepadGlyphStyle style) => AppGamepadPromptMapper.FormatBackToken(style);

    /// <summary>Formats a concise confirm key label for reset confirmation buttons.</summary>
    public static string FormatConfirmToken(GamepadGlyphStyle style) => AppGamepadPromptMapper.FormatConfirmToken(style);

    /// <summary>Releases all generated gamepad glyph textures on Modern UI teardown.</summary>
    public void Dispose()
    {
        if (!bank.Initialized)
            return;

        bank.PsCross?.Dispose();
        bank.PsCircle?.Dispose();
        bank.PsSquare?.Dispose();
        bank.PsTriangle?.Dispose();
        bank.GenSouth?.Dispose();
        bank.GenEast?.Dispose();
        bank.GenWest?.Dispose();
        bank.GenNorth?.Dispose();
        bank = default;
    }

    private ref GlyphBank EnsureLoaded()
    {
        if (bank.Initialized)
            return ref bank;

        bank.PsCross = BuildMaskTexture(PsCrossBitmap, PsCrossColor);
        bank.PsCircle = BuildMaskTexture(PsCircleBitmap, PsCircleColor);
        bank.PsSquare = BuildMaskTexture(PsSquareBitmap, PsSquareColor);
        bank.PsTriangle = BuildMaskTexture(PsTriangleBitmap, PsTriangleColor);
        bank.GenSouth = BuildDotDiamondTexture(0);
        bank.GenEast = BuildDotDiamondTexture(1);
        bank.GenWest = BuildDotDiamondTexture(2);
        bank.GenNorth = BuildDotDiamondTexture(3);
        bank.Initialized = true;
        return ref bank;
    }

    private Texture2D BuildMaskTexture(string[] rows, Vec4u8 color)
    {
        var pixels = new Vec4u8[Size * Size];

        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (rows[y][x] == '#')
                    pixels[y * Size + x] = color;
            }
        }

        return CreateNearestTexture(pixels);
    }

    private Texture2D BuildDotDiamondTexture(int litIndex)
    {
        var pixels = new Vec4u8[Size * Size];
        DrawDot(pixels, 7.5f, 12.5f, litIndex == 0 ? DotLitColor : DotDimColor);
        DrawDot(pixels, 12.5f, 7.5f, litIndex == 1 ? DotLitColor : DotDimColor);
        DrawDot(pixels, 2.5f, 7.5f, litIndex == 2 ? DotLitColor : DotDimColor);
        DrawDot(pixels, 7.5f, 2.5f, litIndex == 3 ? DotLitColor : DotDimColor);
        return CreateNearestTexture(pixels);
    }

    private static void DrawDot(Vec4u8[] pixels, float cx, float cy, Vec4u8 color)
    {
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var dx = x + 0.5f - cx;
                var dy = y + 0.5f - cy;

                if (dx * dx + dy * dy <= 5.2f)
                    pixels[y * Size + x] = color;
            }
        }
    }

    private Texture2D CreateNearestTexture(Vec4u8[] pixels) => new(graphics, (Size, Size))
    {
        Pixels = pixels,
        MagFilter = TextureFilter.Nearest,
        MinFilter = TextureFilter.Nearest,
        WrapS = TextureWrap.ClampToEdge,
        WrapT = TextureWrap.ClampToEdge,
    };

    private struct GlyphBank
    {
        public Texture2D? PsCross;
        public Texture2D? PsCircle;
        public Texture2D? PsSquare;
        public Texture2D? PsTriangle;
        public Texture2D? GenSouth;
        public Texture2D? GenEast;
        public Texture2D? GenWest;
        public Texture2D? GenNorth;
        public bool Initialized;
    }
}
