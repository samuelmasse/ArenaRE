namespace ArenaRE;

/// <summary>
/// Unpacks classic 1994 Arena ornamental BSA sprites (Celtic gold filigree borders, beveled gold corner gems,
/// seamless blank <c>MENU.IMG</c> baroque parchment scroll, soft-alpha calligraphic flourish, and inked
/// <c>AUTOMAP.IMG</c> compass rose).
/// </summary>
internal static class ArenaRetroOrnamentLoader
{
    /// <summary>Container holding unpacked ornamental BSA GPU textures.</summary>
    internal struct OrnamentBank
    {
        public Texture2D? AutomapCompass;
        public Texture2D? GoldFiligreeH;
        public Texture2D? GoldFiligreeV;
        public Texture2D?[]? GoldCorners;
        public Texture2D? MenuBlankScroll;
        public Texture2D? ScrollFlourish;
    }

    /// <summary>Unpacks all ornamental textures from <paramref name="assets"/> into <paramref name="bank"/>.</summary>
    internal static void UnpackAll(
        AppAssetCache assets,
        IGraphics2DBackend graphics,
        ReadOnlySpan<Vec4u8> worldRgba,
        ref OrnamentBank bank)
    {
        UnpackAutomapCompass(assets, graphics, worldRgba, ref bank);
        UnpackPopupFiligree(assets, graphics, worldRgba, ref bank);
        UnpackMenuScrollAssets(assets, graphics, worldRgba, ref bank);
    }

    /// <summary>Disposes all unpacked ornamental GPU textures cleanly.</summary>
    internal static void DisposeAll(ref OrnamentBank bank)
    {
        bank.AutomapCompass?.Dispose();
        bank.GoldFiligreeH?.Dispose();
        bank.GoldFiligreeV?.Dispose();
        bank.MenuBlankScroll?.Dispose();
        bank.ScrollFlourish?.Dispose();

        if (bank.GoldCorners != null)
        {
            for (var i = 0; i < bank.GoldCorners.Length; i++)
                bank.GoldCorners[i]?.Dispose();
        }

        bank = default;
    }

    private static void UnpackAutomapCompass(
        AppAssetCache assets,
        IGraphics2DBackend graphics,
        ReadOnlySpan<Vec4u8> worldRgba,
        ref OrnamentBank bank)
    {
        var auto = assets.TryGetImage("AUTOMAP.IMG");

        if (auto == null)
            return;

        Span<Vec4u8> pal = stackalloc Vec4u8[ArenaPalette.ColorCount];
        ResolvePalette(auto, worldRgba, pal);
        var local = new Box2i(new(242 - auto.Offset.X, 24 - auto.Offset.Y), new(300 - auto.Offset.X, 74 - auto.Offset.Y));
        var pixels = ExtractLocalPixels(auto, pal, local, static c => ComputeLuma(c) < 122, out var w, out var h);

        if (pixels != null && w > 0 && h > 0)
            bank.AutomapCompass = CreateTex(graphics, w, h, pixels, TextureWrap.ClampToEdge, TextureWrap.ClampToEdge);
    }

    private static void UnpackPopupFiligree(
        AppAssetCache assets,
        IGraphics2DBackend graphics,
        ReadOnlySpan<Vec4u8> worldRgba,
        ref OrnamentBank bank)
    {
        var popup = assets.TryGetImage("POPUP3.IMG") ?? assets.TryGetImage("POPUP.IMG");

        if (popup == null)
            return;

        Span<Vec4u8> pal = stackalloc Vec4u8[ArenaPalette.ColorCount];
        ResolvePalette(popup, worldRgba, pal);

        var baseCorner = ExtractLocalPixels(
            popup, pal, new(new(0, 0), new(12, 12)), static c => KeepWarmGold(c), out var cw, out var ch);

        if (baseCorner != null && cw > 0 && ch > 0)
        {
            bank.GoldCorners =
            [
                CreateTex(graphics, cw, ch, baseCorner, TextureWrap.ClampToEdge, TextureWrap.ClampToEdge),
                CreateTex(graphics, cw, ch, MirrorPixels(baseCorner, cw, ch, true, false),
                    TextureWrap.ClampToEdge, TextureWrap.ClampToEdge),
                CreateTex(graphics, cw, ch, MirrorPixels(baseCorner, cw, ch, false, true),
                    TextureWrap.ClampToEdge, TextureWrap.ClampToEdge),
                CreateTex(graphics, cw, ch, MirrorPixels(baseCorner, cw, ch, true, true),
                    TextureWrap.ClampToEdge, TextureWrap.ClampToEdge),
            ];
        }

        var localStartX = Math.Clamp(26 - popup.Offset.X, 0, Math.Max(0, popup.Size.X - 36));
        var localStartY = Math.Clamp(8 - popup.Offset.Y, 0, Math.Max(0, popup.Size.Y - 7));
        var strip = ExtractLocalPixels(
            popup, pal, new(new(localStartX, localStartY), new(localStartX + 35, localStartY + 6)),
            static c => KeepWarmGold(c), out var sw, out var sh);

        if (strip != null && sw > 0 && sh > 0)
        {
            bank.GoldFiligreeH = CreateTex(graphics, sw, sh, strip, TextureWrap.Repeat, TextureWrap.ClampToEdge);
            bank.GoldFiligreeV = CreateTex(graphics, sh, sw, Rotate90Cw(strip, sw, sh), TextureWrap.ClampToEdge, TextureWrap.Repeat);
        }
    }

    private static void UnpackMenuScrollAssets(
        AppAssetCache assets,
        IGraphics2DBackend graphics,
        ReadOnlySpan<Vec4u8> worldRgba,
        ref OrnamentBank bank)
    {
        var menu = assets.TryGetImage("MENU.IMG") ?? assets.TryGetImage("STARTGAM.MNU");

        if (menu == null || menu.Size.X < 300 || menu.Size.Y < 200)
            return;

        Span<Vec4u8> pal = stackalloc Vec4u8[ArenaPalette.ColorCount];
        ResolvePalette(menu, worldRgba, pal);
        (bank.MenuBlankScroll, bank.ScrollFlourish) = ArenaMenuScrollBuilder.Build(menu, graphics, pal);
    }

    private static Vec4u8[]? ExtractLocalPixels(
        ImgGraphic src,
        ReadOnlySpan<Vec4u8> palette,
        Box2i rect,
        Func<Vec4u8, bool> keepPredicate,
        out int w,
        out int h)
    {
        var minX = Math.Clamp(rect.Min.X, 0, Math.Max(0, src.Size.X - 1));
        var minY = Math.Clamp(rect.Min.Y, 0, Math.Max(0, src.Size.Y - 1));
        var maxX = Math.Clamp(rect.Max.X, minX, Math.Max(0, src.Size.X - 1));
        var maxY = Math.Clamp(rect.Max.Y, minY, Math.Max(0, src.Size.Y - 1));
        w = maxX - minX + 1;
        h = maxY - minY + 1;

        if (w <= 0 || h <= 0)
            return null;

        var pixels = new Vec4u8[w * h];

        for (var y = 0; y < h; y++)
        {
            var srcRow = (minY + y) * src.Size.X + minX;
            var dstRow = y * w;

            for (var x = 0; x < w; x++)
            {
                var idx = src.Pixels[srcRow + x];

                if (idx == 0)
                    continue;

                var c = palette[idx];

                if (keepPredicate(c))
                    pixels[dstRow + x] = c;
            }
        }

        return pixels;
    }

    private static int ComputeLuma(Vec4u8 c) => (c.X * 77 + c.Y * 150 + c.Z * 29) >> 8;

    private static bool KeepWarmGold(Vec4u8 c) => c.X > 95 && c.Y > 60 && c.X - c.Z > 32;

    private static Vec4u8[] MirrorPixels(Vec4u8[] src, int w, int h, bool flipX, bool flipY)
    {
        var dst = new Vec4u8[w * h];

        for (var y = 0; y < h; y++)
        {
            var sy = flipY ? h - 1 - y : y;

            for (var x = 0; x < w; x++)
                dst[y * w + x] = src[sy * w + (flipX ? w - 1 - x : x)];
        }

        return dst;
    }

    private static Vec4u8[] Rotate90Cw(Vec4u8[] src, int w, int h)
    {
        var dst = new Vec4u8[w * h];

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
                dst[x * h + (h - 1 - y)] = src[y * w + x];
        }

        return dst;
    }

    private static Texture2D CreateTex(
        IGraphics2DBackend graphics, int w, int h, Vec4u8[] pixels, TextureWrap wrapS, TextureWrap wrapT) =>
        new(graphics, ((uint)w, (uint)h))
        {
            Pixels = pixels,
            MagFilter = TextureFilter.Nearest,
            MinFilter = TextureFilter.Nearest,
            WrapS = wrapS,
            WrapT = wrapT,
        };

    private static void ResolvePalette(ImgGraphic img, ReadOnlySpan<Vec4u8> fallback, Span<Vec4u8> dst)
    {
        if (img.Palette != null)
            ArenaRetroSprites.UnpackPalette(img.Palette, dst);
        else fallback.CopyTo(dst);
    }
}
