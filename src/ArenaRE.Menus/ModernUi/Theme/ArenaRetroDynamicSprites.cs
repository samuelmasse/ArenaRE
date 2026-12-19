namespace ArenaRE;

/// <summary>
/// Manages dynamic GPU <see cref="Texture2D"/> surfaces updated from live Arena gameplay state
/// (scrolling skull compass, player portrait with status backdrop, paperdoll, and automap/save previews).
/// </summary>
[App]
public class ArenaRetroDynamicSprites(
    AppAssetCache assets,
    AppPaperdollRenderer paperdoll,
    IGraphics2DBackend graphics) : IDisposable
{
    private const int CompassWidth = 38;
    private const int CompassHeight = 19;
    private const int PortraitWidth = 40;
    private const int PortraitHeight = 30;
    private const int PortraitOriginX = 14;
    private const int PortraitOriginY = 166;

    private readonly ClassicFramebuffer scratchFb = new();
    private readonly Vec4u8[] compassRgba = new Vec4u8[CompassWidth * CompassHeight];
    private readonly Vec4u8[] portraitRgba = new Vec4u8[PortraitWidth * PortraitHeight];
    private DynamicState state = new() { LastHeading = -1, LastPortraitKey = -1 };

    /// <summary>Updates and returns the crisp scrolling skull compass texture for <paramref name="headingSteps"/>.</summary>
    public Texture2D? UpdateCompass(int headingSteps)
    {
        var heading = headingSteps & 0x1FF;

        if (state.CompassTex != null && state.LastHeading == heading)
            return state.CompassTex;

        var slider = assets.TryGetImage("SLIDER.IMG");
        var frame = assets.TryGetImage("COMPASS.IMG");
        var worldPal = assets.WorldPalette;

        if (slider == null || frame == null || worldPal == null)
            return state.CompassTex;

        Span<Vec4u8> pal = stackalloc Vec4u8[ArenaPalette.ColorCount];
        ArenaRetroSprites.UnpackPalette(worldPal, pal);
        compassRgba.AsSpan().Clear();

        BlitCompassSlider(slider, pal, heading);
        BlitCompassBezel(frame, pal);

        state.CompassTex ??= CreateDynamicTexture(CompassWidth, CompassHeight);
        state.CompassTex.Pixels = compassRgba;
        state.LastHeading = heading;
        return state.CompassTex;
    }

    /// <summary>Updates and returns the live 40x30 player portrait texture with its active status condition backdrop.</summary>
    public Texture2D? UpdatePortrait(WorldPlayer player)
    {
        var status = LevelClassicHudRenderer.ResolvePortraitStatus(player);
        var key = (player.Identity.RaceIndex << 16)
            | (player.Identity.FaceIndex << 8)
            | (player.Identity.IsFemale ? 0x80 : 0)
            | (int)status;

        if (state.PortraitTex != null && state.LastPortraitKey == key)
            return state.PortraitTex;

        var worldPal = assets.WorldPalette;

        if (worldPal == null)
            return state.PortraitTex;

        Span<Vec4u8> pal = stackalloc Vec4u8[ArenaPalette.ColorCount];
        ArenaRetroSprites.UnpackPalette(worldPal, pal);

        scratchFb.Pixels.Clear();
        DrawStatusBackdrop(status);
        paperdoll.DrawHudPortrait(scratchFb, player.Identity.RaceIndex, player.Identity.IsFemale, player.Identity.FaceIndex, 0);

        var fbPixels = scratchFb.Pixels;

        for (var y = 0; y < PortraitHeight; y++)
        {
            var srcOff = (PortraitOriginY + y) * ClassicFramebuffer.Width + PortraitOriginX;
            var dstOff = y * PortraitWidth;

            for (var x = 0; x < PortraitWidth; x++)
                portraitRgba[dstOff + x] = pal[fbPixels[srcOff + x]];
        }

        state.PortraitTex ??= CreateDynamicTexture(PortraitWidth, PortraitHeight);
        state.PortraitTex.Pixels = portraitRgba;
        state.LastPortraitKey = key;
        return state.PortraitTex;
    }

    /// <summary>Updates and returns a 320x200 texture from a live <see cref="ClassicFramebuffer"/>.</summary>
    public Texture2D UpdateClassicViewTexture(ClassicFramebuffer screen)
    {
        state.ClassicViewBuf ??= new Vec4u8[ClassicFramebuffer.PixelCount];
        state.ClassicViewTex ??= CreateDynamicTexture(ClassicFramebuffer.Width, ClassicFramebuffer.Height);
        var pal = screen.PaletteRgb6;
        var src = screen.Pixels;
        var dst = state.ClassicViewBuf;

        for (var i = 0; i < ClassicFramebuffer.PixelCount; i++)
        {
            var off = src[i] * 3;
            dst[i] = new(Expand6To8(pal[off]), Expand6To8(pal[off + 1]), Expand6To8(pal[off + 2]), 255);
        }

        state.ClassicViewTex.Pixels = dst;
        return state.ClassicViewTex;
    }

    /// <summary>Updates and returns a cropped dynamic texture extracted from <paramref name="screen"/>.</summary>
    public Texture2D UpdateCroppedClassicView(ClassicFramebuffer screen, int srcX, int srcY, int width, int height)
    {
        if (state.CropTex == null || state.CropSize.X != width || state.CropSize.Y != height)
        {
            state.CropTex?.Dispose();
            state.CropTex = CreateDynamicTexture(width, height);
            state.CropBuf = new Vec4u8[width * height];
            state.CropSize = new(width, height);
        }

        var pal = screen.PaletteRgb6;
        var src = screen.Pixels;
        var dst = state.CropBuf!;

        for (var y = 0; y < height; y++)
        {
            var rowSrc = (srcY + y) * ClassicFramebuffer.Width + srcX;
            var rowDst = y * width;

            for (var x = 0; x < width; x++)
            {
                var off = src[rowSrc + x] * 3;
                dst[rowDst + x] = new(Expand6To8(pal[off]), Expand6To8(pal[off + 1]), Expand6To8(pal[off + 2]), 255);
            }
        }

        state.CropTex.Pixels = dst;
        return state.CropTex;
    }

    /// <summary>Updates and returns a 320x200 texture from an indexed classic framebuffer (used for paperdoll/maps/previews).</summary>
    public Texture2D UpdateClassicViewTexture(ReadOnlySpan<byte> indexedPixels, ReadOnlySpan<byte> paletteRgba8)
    {
        state.ClassicViewBuf ??= new Vec4u8[ClassicFramebuffer.PixelCount];
        state.ClassicViewTex ??= CreateDynamicTexture(ClassicFramebuffer.Width, ClassicFramebuffer.Height);
        var dst = state.ClassicViewBuf;

        for (var i = 0; i < ClassicFramebuffer.PixelCount; i++)
        {
            var off = indexedPixels[i] * 4;
            dst[i] = new(paletteRgba8[off], paletteRgba8[off + 1], paletteRgba8[off + 2], 255);
        }

        state.ClassicViewTex.Pixels = dst;
        return state.ClassicViewTex;
    }

    /// <summary>Releases all dynamic GPU textures cleanly.</summary>
    public void Dispose()
    {
        state.CompassTex?.Dispose();
        state.PortraitTex?.Dispose();
        state.ClassicViewTex?.Dispose();
        state.CropTex?.Dispose();
        state = new() { LastHeading = -1, LastPortraitKey = -1 };
    }

    private static byte Expand6To8(byte v6) => (byte)((v6 << 2) | (v6 >> 4));

    private void BlitCompassSlider(ImgGraphic slider, ReadOnlySpan<Vec4u8> pal, int headingSteps)
    {
        if (slider.Size.X < 32 || slider.Size.Y < 7)
            return;

        var srcX = ((headingSteps + 0xE0) & 0x1FF) >> 1;
        var srcPixels = slider.Pixels;

        for (var row = 0; row < 7; row++)
        {
            var dstOff = (7 + row) * CompassWidth + 3;
            var srcOff = row * slider.Size.X;

            for (var col = 0; col < 32; col++)
                compassRgba[dstOff + col] = pal[srcPixels[srcOff + ((srcX + col) % slider.Size.X)]];
        }
    }

    private void BlitCompassBezel(ImgGraphic frame, ReadOnlySpan<Vec4u8> pal)
    {
        var maxY = Math.Min(CompassHeight, frame.Size.Y);
        var maxX = Math.Min(CompassWidth, frame.Size.X);
        var srcPixels = frame.Pixels;

        for (var y = 0; y < maxY; y++)
        {
            var srcOff = y * frame.Size.X;
            var dstOff = y * CompassWidth;

            for (var x = 0; x < maxX; x++)
            {
                var idx = srcPixels[srcOff + x];

                if (idx != 0)
                    compassRgba[dstOff + x] = pal[idx];
            }
        }
    }

    private void DrawStatusBackdrop(HudPortraitStatus status)
    {
        var statusCif = assets.TryGetCif("STATUS.CIF");

        if (statusCif == null || statusCif.Frames.Count == 0)
            return;

        var idx = Math.Clamp(LevelClassicHudRenderer.ResolveStatusCifFrameIndex(status), 0, statusCif.Frames.Count - 1);
        var frame = statusCif.Frames[idx];
        var pos = frame.Offset.X > 0 || frame.Offset.Y > 0 ? frame.Offset : new Vec2i(PortraitOriginX, PortraitOriginY);
        scratchFb.DrawCifFrame(statusCif, idx, pos, true);
    }

    private Texture2D CreateDynamicTexture(int width, int height) => new(graphics, ((uint)width, (uint)height))
    {
        MagFilter = TextureFilter.Nearest,
        MinFilter = TextureFilter.Nearest,
        WrapS = TextureWrap.ClampToEdge,
        WrapT = TextureWrap.ClampToEdge,
    };

    private struct DynamicState
    {
        public Texture2D? CompassTex;
        public Texture2D? PortraitTex;
        public Texture2D? ClassicViewTex;
        public Vec4u8[]? ClassicViewBuf;
        public Texture2D? CropTex;
        public Vec4u8[]? CropBuf;
        public Vec2i CropSize;
        public int LastHeading;
        public int LastPortraitKey;
    }
}
