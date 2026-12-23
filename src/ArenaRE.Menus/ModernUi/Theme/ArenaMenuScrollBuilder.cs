namespace ArenaRE;

/// <summary>
/// Synthesizes a seamless text-free <c>MENU.IMG</c> parchment scroll (preserving the authentic wooden rollers,
/// torn deckled edges, and continuous closed ruby-and-vine baroque frame) and soft-alpha calligraphic flourish.
/// </summary>
public static class ArenaMenuScrollBuilder
{
    private const int MenuCropX0 = 28;
    private const int MenuCropW = 272;
    private const int MenuCropH = 200;

    /// <summary>Builds the blank <c>MENU.IMG</c> scroll and soft-alpha symmetric botanical flourish.</summary>
    public static (Texture2D BlankScroll, Texture2D Flourish) Build(
        ImgGraphic menu,
        IGraphics2DBackend graphics,
        ReadOnlySpan<Vec4u8> pal) =>
        (BuildCleanMenuScroll(menu, graphics, pal), BuildCleanFlourish(menu, graphics, pal));

    private static Texture2D BuildCleanMenuScroll(ImgGraphic menu, IGraphics2DBackend graphics, ReadOnlySpan<Vec4u8> pal)
    {
        var parchPool = CollectSortedParchmentPool(menu, pal);
        var srcW = menu.Size.X;
        var srcH = menu.Size.Y;
        var isInk = BuildInkMask(menu, pal);
        var pixels = new Vec4u8[MenuCropW * MenuCropH];

        for (var y = 0; y < MenuCropH; y++)
        {
            var sy = y - menu.Offset.Y;

            for (var x = 0; x < MenuCropW; x++)
            {
                var sx = MenuCropX0 + x - menu.Offset.X;

                if ((uint)sx >= (uint)srcW || (uint)sy >= (uint)srcH)
                    continue;

                var screenX = MenuCropX0 + x;
                var idx = menu.Pixels[sy * srcW + sx];

                if (idx == 0)
                    continue;

                if (IsInteriorArtBox(screenX, y) && HasInteriorInkNear(isInk, srcW, srcH, sx, sy, menu.Offset))
                {
                    pixels[y * MenuCropW + x] = SampleParchmentGrain(screenX, y, parchPool);
                    continue;
                }

                pixels[y * MenuCropW + x] = pal[idx];
            }
        }

        return CreateClampTex(graphics, MenuCropW, MenuCropH, pixels);
    }

    private static bool[] BuildInkMask(ImgGraphic menu, ReadOnlySpan<Vec4u8> pal)
    {
        var srcW = menu.Size.X;
        var srcH = menu.Size.Y;
        var isInk = new bool[srcW * srcH];

        for (var y = 0; y < srcH; y++)
        {
            var row = y * srcW;

            for (var x = 0; x < srcW; x++)
            {
                var idx = menu.Pixels[row + x];

                if (idx == 0)
                    continue;

                var c = pal[idx];
                var luma = ComputeLuma(c);
                var isRed = c.X > 105 && c.Y < 70 && c.Z < 70;
                isInk[row + x] = luma < 118 || isRed;
            }
        }

        return isInk;
    }

    private static Texture2D BuildCleanFlourish(ImgGraphic menu, IGraphics2DBackend graphics, ReadOnlySpan<Vec4u8> pal)
    {
        const int fx0 = 82;
        const int fx1 = 252;
        const int fy0 = 68;
        const int fy1 = 99;
        const int fw = fx1 - fx0 + 1;
        const int fh = fy1 - fy0 + 1;

        var pixels = new Vec4u8[fw * fh];

        for (var y = 0; y < fh; y++)
        {
            var screenY = fy0 + y;
            var sy = screenY - menu.Offset.Y;

            if ((uint)sy >= (uint)menu.Size.Y)
                continue;

            for (var x = 0; x < fw; x++)
            {
                var screenX = fx0 + x;

                if (screenY <= 77 && (screenX < 85 || screenX > 250))
                    continue;

                var sx = screenX - menu.Offset.X;

                if ((uint)sx >= (uint)menu.Size.X)
                    continue;

                var idx = menu.Pixels[sy * menu.Size.X + sx];

                if (idx == 0)
                    continue;

                var c = pal[idx];
                var luma = ComputeLuma(c);

                if (luma >= 124)
                    continue;

                var alpha = (byte)Math.Clamp((int)((126 - luma) * 5.2f), 0, 255);
                pixels[y * fw + x] = new(c.X, c.Y, c.Z, alpha);
            }
        }

        return CreateClampTex(graphics, fw, fh, pixels);
    }

    private static Vec4u8[] CollectSortedParchmentPool(ImgGraphic menu, ReadOnlySpan<Vec4u8> pal)
    {
        var pool = new List<Vec4u8>(1024);

        for (var sy = 40; sy <= 50; sy++)
        {
            var ly = sy - menu.Offset.Y;

            if ((uint)ly >= (uint)menu.Size.Y)
                continue;

            for (var sx = 122; sx <= 212; sx++)
            {
                var lx = sx - menu.Offset.X;

                if ((uint)lx >= (uint)menu.Size.X)
                    continue;

                var idx = menu.Pixels[ly * menu.Size.X + lx];

                if (idx != 0)
                    pool.Add(pal[idx]);
            }
        }

        if (pool.Count == 0)
            return [new(169, 126, 76, 255)];

        pool.Sort((a, b) => ComputeLuma(a).CompareTo(ComputeLuma(b)));
        return [.. pool];
    }

    private static Vec4u8 SampleParchmentGrain(int x, int y, Vec4u8[] sortedPool)
    {
        var wave = MathF.Sin(x * 0.17f + y * 0.13f) * 0.35f + MathF.Cos(x * 0.09f - y * 0.21f) * 0.35f;
        var hash = ((x * 73 + y * 179) ^ (x * 19 - y * 41)) & 255;
        var fine = (hash / 255f - 0.5f) * 0.55f;
        var t = Math.Clamp(0.5f + wave * 0.45f + fine, 0f, 0.999f);
        return sortedPool[(int)(t * sortedPool.Length)];
    }

    private static bool IsInteriorArtBox(int screenX, int screenY) =>
        (screenY is >= 50 and <= 66 && screenX is >= 86 and <= 248)
        || (screenY is >= 67 and <= 76 && screenX is >= 85 and <= 250)
        || (screenY is >= 77 and <= 101 && screenX is >= 80 and <= 255)
        || (screenY is >= 104 and <= 119 && screenX is >= 92 and <= 245)
        || (screenY is >= 120 and <= 165 && screenX is >= 132 and <= 204);

    private static bool HasInteriorInkNear(bool[] isInk, int w, int h, int sx, int sy, Vec2i offset)
    {
        if (isInk[sy * w + sx])
            return true;

        for (var dy = -1; dy <= 1; dy++)
        {
            var ny = sy + dy;

            if ((uint)ny >= (uint)h)
                continue;

            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = sx + dx;

                if ((uint)nx >= (uint)w)
                    continue;

                if (isInk[ny * w + nx] && IsInteriorArtBox(nx + offset.X, ny + offset.Y))
                    return true;
            }
        }

        return false;
    }

    private static int ComputeLuma(Vec4u8 c) => (c.X * 77 + c.Y * 150 + c.Z * 29) >> 8;

    private static Texture2D CreateClampTex(IGraphics2DBackend graphics, int w, int h, Vec4u8[] pixels) =>
        new(graphics, ((uint)w, (uint)h))
        {
            Pixels = pixels,
            MagFilter = TextureFilter.Nearest,
            MinFilter = TextureFilter.Nearest,
            WrapS = TextureWrap.ClampToEdge,
            WrapT = TextureWrap.ClampToEdge,
        };
}
