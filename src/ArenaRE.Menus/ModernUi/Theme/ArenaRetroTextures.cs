namespace ArenaRE;

/// <summary>
/// Synthesizes seamless 256x256 retro 2D stone, slate, gold, marble, teal, and parchment textures
/// using <see cref="FnGraph"/> hypertorus <c>GenTileable2D</c> sampling and Arena VGA ramps.
/// </summary>
[App]
public class ArenaRetroTextures(FnGraph noise, IGraphics2DBackend graphics) : IDisposable
{
    /// <summary>Resolution in texels of each seamless procedural retro tile.</summary>
    public const int TileSize = 256;

    private const int TilePixelCount = TileSize * TileSize;

    private TextureBank bank;
    private bool initialized;

    /// <summary>Gets the seamless OP.IMG dark blue-charcoal granite panel texture.</summary>
    public Texture2D OpGranite => EnsureLoaded().OpGranite!;

    /// <summary>Gets the seamless chiseled slate texture for stone buttons and idle tabs.</summary>
    public Texture2D BtnSlate => EnsureLoaded().BtnSlate!;

    /// <summary>Gets the seamless warm-bronze mottled stone texture for focused buttons and rows.</summary>
    public Texture2D BtnGoldSelected => EnsureLoaded().BtnGoldSelected!;

    /// <summary>Gets the seamless hammered gold plaque texture for active tabs and signboards.</summary>
    public Texture2D GoldPlaque => EnsureLoaded().GoldPlaque!;

    /// <summary>Gets the seamless MarbleTiles dark-indigo veined marble texture.</summary>
    public Texture2D IndigoMarble => EnsureLoaded().IndigoMarble!;

    /// <summary>Gets the seamless CHARBK dark teal dungeon marble texture.</summary>
    public Texture2D TealMarble => EnsureLoaded().TealMarble!;

    /// <summary>Gets the seamless coarse dark dungeon stone texture for Character Sheet inventory.</summary>
    public Texture2D InvDarkStone => EnsureLoaded().InvDarkStone!;

    /// <summary>Gets the seamless weathered tan parchment texture for maps and journal scrolls.</summary>
    public Texture2D Parchment => EnsureLoaded().Parchment!;

    /// <summary>Releases all generated GPU textures cleanly on shutdown.</summary>
    public void Dispose()
    {
        if (!initialized)
            return;

        bank.OpGranite?.Dispose();
        bank.BtnSlate?.Dispose();
        bank.BtnGoldSelected?.Dispose();
        bank.GoldPlaque?.Dispose();
        bank.IndigoMarble?.Dispose();
        bank.TealMarble?.Dispose();
        bank.InvDarkStone?.Dispose();
        bank.Parchment?.Dispose();
        bank = default;
        initialized = false;
    }

    private ref TextureBank EnsureLoaded()
    {
        if (initialized)
            return ref bank;

        var primary = new float[TilePixelCount];
        var detail = new float[TilePixelCount];
        var pixels = new Vec4u8[TilePixelCount];

        bank.OpGranite = BuildMaterial(primary, detail, pixels, ArenaRetroPalette.OpGraniteRamp, 101, 0.022f, 0.022f, 0.72f, 0.09f);
        bank.BtnSlate = BuildMaterial(primary, detail, pixels, ArenaRetroPalette.BtnSlateRamp, 211, 0.032f, 0.032f, 0.65f, 0.09f);
        bank.BtnGoldSelected = BuildMaterial(
            primary, detail, pixels, ArenaRetroPalette.BtnGoldSelectedRamp, 419, 0.030f, 0.030f, 0.74f, 0.09f);
        bank.GoldPlaque = BuildMaterial(primary, detail, pixels, ArenaRetroPalette.GoldPlaqueRamp, 523, 0.028f, 0.022f, 0.64f, 0.11f);
        bank.IndigoMarble = BuildMaterial(primary, detail, pixels, ArenaRetroPalette.IndigoMarbleRamp, 631, 0.020f, 0.020f, 0.76f, 0.08f);
        bank.TealMarble = BuildMaterial(primary, detail, pixels, ArenaRetroPalette.TealMarbleRamp, 811, 0.026f, 0.026f, 0.78f, 0.10f);
        bank.InvDarkStone = BuildMaterial(primary, detail, pixels, ArenaRetroPalette.InvDarkStoneRamp, 1013, 0.024f, 0.024f, 0.70f, 0.10f);
        bank.Parchment = BuildMaterial(primary, detail, pixels, ArenaRetroPalette.ParchmentRamp, 1213, 0.018f, 0.008f, 0.54f, 0.09f);
        initialized = true;
        return ref bank;
    }

    private Texture2D BuildMaterial(
        float[] primary,
        float[] detail,
        Vec4u8[] pixels,
        ReadOnlySpan<Vec4u8> ramp,
        int seed,
        float stepX,
        float stepY,
        float primaryWeight,
        float ditherAmount)
    {
        var baseSource = noise.Create(FnNodeType.Simplex)
            .Float(FnFloatVariable.FeatureScale, 1.0f);
        var fbm = noise.Create(FnNodeType.FractalFbm)
            .Integer(FnIntegerVariable.Octaves, 4)
            .Hybrid(FnHybrid.Gain, 0.52f)
            .Source(FnSource.Source, baseSource);
        var warped = noise.Create(FnNodeType.DomainWarpSimplex)
            .Float(FnFloatVariable.FeatureScale, 1.2f)
            .Hybrid(FnHybrid.WarpAmplitude, 0.35f)
            .Source(FnSource.Source, fbm);

        var grainSource = noise.Create(FnNodeType.White);
        Span<float> minMax = stackalloc float[2];
        warped.GenTileable2D(primary, (TileSize, TileSize), (stepX, stepY), seed, minMax);
        grainSource.GenTileable2D(detail, (TileSize, TileSize), (stepX * 4f, stepY * 4f), seed + 997);

        var min = minMax[0];
        var invRange = 1f / MathF.Max(0.0001f, minMax[1] - min);
        var detailWeight = 1f - primaryWeight;

        for (var y = 0; y < TileSize; y++)
        {
            var rowOff = y * TileSize;

            for (var x = 0; x < TileSize; x++)
            {
                var idx = rowOff + x;
                var n = (primary[idx] - min) * invRange;
                var g = detail[idx] * 0.5f + 0.5f;
                var t = n * primaryWeight + g * detailWeight;
                pixels[idx] = ArenaRetroPalette.SampleDithered(ramp, t, x, y, ditherAmount);
            }
        }

        return CreateRepeatingNearest(pixels);
    }

    private Texture2D CreateRepeatingNearest(ReadOnlySpan<Vec4u8> pixels) => new(graphics, (TileSize, TileSize))
    {
        Pixels = pixels,
        MagFilter = TextureFilter.Nearest,
        MinFilter = TextureFilter.Nearest,
        WrapS = TextureWrap.Repeat,
        WrapT = TextureWrap.Repeat,
    };

    private struct TextureBank
    {
        public Texture2D? OpGranite;
        public Texture2D? BtnSlate;
        public Texture2D? BtnGoldSelected;
        public Texture2D? GoldPlaque;
        public Texture2D? IndigoMarble;
        public Texture2D? TealMarble;
        public Texture2D? InvDarkStone;
        public Texture2D? Parchment;
    }
}
