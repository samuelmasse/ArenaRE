namespace ArenaRE;

/// <summary>Generates crisp 16x16 nearest-filtered pixel-art icons (gear, reset, expand arrows) for Modern Controls.</summary>
[App]
public class AppModernControlsIcons(IGraphics2DBackend graphics) : IDisposable
{
    private const int Size = 16;

    private static readonly string[] GearBitmap =
    [
        "......####......",
        "......####......",
        "..##..####..##..",
        ".##############.",
        ".####......####.",
        "..###..##..###..",
        "#####.####.#####",
        "#####.####.#####",
        "#####.####.#####",
        "#####.####.#####",
        "..###..##..###..",
        ".####......####.",
        ".##############.",
        "..##..####..##..",
        "......####......",
        "......####......",
    ];

    private static readonly string[] ResetBitmap =
    [
        ".....######.....",
        "...##########...",
        "..###......###..",
        ".###........###.",
        ".##..........##.",
        "####............",
        ".###............",
        "..##............",
        ".............##.",
        ".##..........##.",
        ".###........###.",
        "..###......###..",
        "...##########...",
        ".....######.....",
        "................",
        "................",
    ];

    private static readonly string[] ArrowDownBitmap =
    [
        "................",
        "................",
        "................",
        "..############..",
        "..############..",
        "...##########...",
        "....########....",
        ".....######.....",
        "......####......",
        ".......##.......",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static readonly string[] ArrowRightBitmap =
    [
        "................",
        "................",
        "....##..........",
        "....###.........",
        "....####........",
        "....#####.......",
        "....######......",
        "....#######.....",
        "....#######.....",
        "....######......",
        "....#####.......",
        "....####........",
        "....###.........",
        "....##..........",
        "................",
        "................",
    ];

    private IconBank bank;

    /// <summary>Gets the 16x16 white-masked gear icon texture (tint with <c>TextureColorV</c>).</summary>
    public Texture2D Gear => EnsureLoaded().Gear!;
    /// <summary>Gets the 16x16 white-masked reset arrow icon texture.</summary>
    public Texture2D Reset => EnsureLoaded().Reset!;
    /// <summary>Gets the 16x16 white-masked downward disclosure triangle texture.</summary>
    public Texture2D ArrowDown => EnsureLoaded().ArrowDown!;
    /// <summary>Gets the 16x16 white-masked rightward disclosure triangle texture.</summary>
    public Texture2D ArrowRight => EnsureLoaded().ArrowRight!;

    /// <summary>Releases all generated icon textures cleanly on host teardown.</summary>
    public void Dispose()
    {
        if (!bank.Initialized)
            return;

        bank.Gear?.Dispose();
        bank.Reset?.Dispose();
        bank.ArrowDown?.Dispose();
        bank.ArrowRight?.Dispose();
        bank = default;
    }

    private ref IconBank EnsureLoaded()
    {
        if (bank.Initialized)
            return ref bank;

        bank.Gear = BuildTexture(GearBitmap);
        bank.Reset = BuildTexture(ResetBitmap);
        bank.ArrowDown = BuildTexture(ArrowDownBitmap);
        bank.ArrowRight = BuildTexture(ArrowRightBitmap);
        bank.Initialized = true;
        return ref bank;
    }

    private Texture2D BuildTexture(string[] rows)
    {
        var pixels = new Vec4u8[Size * Size];

        for (var y = 0; y < Size; y++)
        {
            var row = rows[y];

            for (var x = 0; x < Size; x++)
            {
                if (row[x] == '#')
                    pixels[y * Size + x] = new(255, 255, 255, 255);
            }
        }

        return new(graphics, (Size, Size))
        {
            Pixels = pixels,
            MagFilter = TextureFilter.Nearest,
            MinFilter = TextureFilter.Nearest,
            WrapS = TextureWrap.ClampToEdge,
            WrapT = TextureWrap.ClampToEdge,
        };
    }

    private struct IconBank
    {
        public Texture2D? Gear;
        public Texture2D? Reset;
        public Texture2D? ArrowDown;
        public Texture2D? ArrowRight;
        public bool Initialized;
    }
}
