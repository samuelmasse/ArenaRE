namespace ArenaRE;

/// <summary>Computes per-row UI diff spans and composites modal, steady subscreen, and two-buffer dissolve overlays.</summary>
public static class ModernOverlayRowCompositor
{
    private const int Width = ClassicFramebuffer.Width;

    /// <summary>Scans <paramref name="rowCount"/> viewport rows to find the primary solid diff span per row.</summary>
    public static void ComputePerRowDiffSpans(
        Span<short> minX,
        Span<short> maxX,
        Span<bool> isSolid,
        ReadOnlySpan<byte> source,
        ReadOnlySpan<byte> backdrop,
        int rowCount)
    {
        for (var y = 0; y < rowCount; y++)
        {
            minX[y] = Width;
            maxX[y] = -1;
            isSolid[y] = false;
        }

        if (source.Length < rowCount * Width || backdrop.Length < rowCount * Width)
            return;

        for (var y = 0; y < rowCount; y++)
            ScanRowDiffSpan(minX, maxX, isSolid, y, source.Slice(y * Width, Width), backdrop.Slice(y * Width, Width));
    }

    /// <summary>Composites single-buffer gameplay modal or dissolve rows onto <paramref name="overlayRgba"/>.</summary>
    public static void CompositeModalRows(
        Span<uint> overlayRgba,
        ReadOnlySpan<uint> packedPalette,
        ReadOnlySpan<short> rowMinX,
        ReadOnlySpan<short> rowMaxX,
        ReadOnlySpan<bool> rowIsSolid,
        ReadOnlySpan<byte> modalSource,
        ReadOnlySpan<byte> preModalWorld,
        ReadOnlySpan<byte> revealMask,
        int topY,
        bool isDissolving,
        bool isDissolvingOut,
        bool dissolveFromBlack)
    {
        if (modalSource.Length < topY * Width || preModalWorld.Length < topY * Width)
            return;

        var hasMask = isDissolving && revealMask.Length >= topY * Width;
        var maskUnrevealedBlack = hasMask && dissolveFromBlack && !isDissolvingOut;

        for (var y = 0; y < topY; y++)
        {
            var minX = rowMinX[y];
            var maxX = rowMaxX[y];

            if (!maskUnrevealedBlack && maxX < minX)
                continue;

            CompositeModalRow(
                overlayRgba, packedPalette, modalSource, preModalWorld, revealMask,
                y * Width, minX, maxX, rowIsSolid[y], hasMask, isDissolvingOut, maskUnrevealedBlack);
        }
    }

    private static void CompositeModalRow(
        Span<uint> overlayRgba,
        ReadOnlySpan<uint> packedPalette,
        ReadOnlySpan<byte> modalSource,
        ReadOnlySpan<byte> preModalWorld,
        ReadOnlySpan<byte> revealMask,
        int rowOff,
        short minX,
        short maxX,
        bool solid,
        bool hasMask,
        bool isDissolvingOut,
        bool maskUnrevealedBlack)
    {
        for (var x = 0; x < Width; x++)
        {
            var off = rowOff + x;

            if (maskUnrevealedBlack && revealMask[off] == 0)
            {
                overlayRgba[off] = packedPalette[0];
                continue;
            }

            if (!(solid && x >= minX && x <= maxX) && modalSource[off] == preModalWorld[off])
                continue;

            if (hasMask && (isDissolvingOut ? revealMask[off] != 0 : revealMask[off] == 0))
                continue;

            overlayRgba[off] = packedPalette[modalSource[off]];
        }
    }

    /// <summary>Composites steady non-dissolving subscreen UI rows onto <paramref name="overlayRgba"/>.</summary>
    public static void CompositeSteadyRows(
        Span<uint> overlayRgba,
        ReadOnlySpan<uint> packedPalette,
        ReadOnlySpan<short> rowMinX,
        ReadOnlySpan<short> rowMaxX,
        ReadOnlySpan<bool> rowIsSolid,
        ReadOnlySpan<byte> src,
        ReadOnlySpan<byte> backdrop,
        int topY)
    {
        var pixelLimit = topY * Width;

        if (src.Length < pixelLimit || backdrop.Length < pixelLimit)
            return;

        for (var y = 0; y < topY; y++)
        {
            var minX = rowMinX[y];
            var maxX = rowMaxX[y];

            if (maxX < minX)
                continue;

            var solid = rowIsSolid[y];
            var rowOff = y * Width;

            for (var x = 0; x < Width; x++)
            {
                var off = rowOff + x;
                var inSolidSpan = solid && x >= minX && x <= maxX;

                if (inSolidSpan || src[off] != backdrop[off])
                    overlayRgba[off] = packedPalette[src[off]];
            }
        }
    }

    /// <summary>Composites a two-buffer pixel dissolve onto <paramref name="overlayRgba"/>.</summary>
    public static void CompositeTwoBufferDissolveRows(
        Span<uint> overlayRgba,
        ReadOnlySpan<uint> packedPalette,
        ReadOnlySpan<short> fromMinX,
        ReadOnlySpan<short> fromMaxX,
        ReadOnlySpan<bool> fromIsSolid,
        ReadOnlySpan<short> toMinX,
        ReadOnlySpan<short> toMaxX,
        ReadOnlySpan<bool> toIsSolid,
        ReadOnlySpan<byte> fromPixels,
        ReadOnlySpan<byte> toPixels,
        ReadOnlySpan<byte> backdrop,
        ReadOnlySpan<byte> revealMask,
        int topY,
        bool dissolveFromBlack)
    {
        var pixelLimit = topY * Width;

        if (fromPixels.Length < pixelLimit || toPixels.Length < pixelLimit || backdrop.Length < pixelLimit)
            return;

        for (var y = 0; y < topY; y++)
        {
            var fMin = fromMinX[y];
            var fMax = fromMaxX[y];
            var tMin = toMinX[y];
            var tMax = toMaxX[y];

            if (!dissolveFromBlack && fMax < fMin && tMax < tMin)
                continue;

            CompositeTwoBufferDissolveRow(
                overlayRgba, packedPalette, fromPixels, toPixels, backdrop, revealMask,
                y * Width, fMin, fMax, fromIsSolid[y], tMin, tMax, toIsSolid[y], dissolveFromBlack);
        }
    }

    private static void CompositeTwoBufferDissolveRow(
        Span<uint> overlayRgba,
        ReadOnlySpan<uint> packedPalette,
        ReadOnlySpan<byte> fromPixels,
        ReadOnlySpan<byte> toPixels,
        ReadOnlySpan<byte> backdrop,
        ReadOnlySpan<byte> revealMask,
        int rowOff,
        short fMin,
        short fMax,
        bool fSolid,
        short tMin,
        short tMax,
        bool tSolid,
        bool dissolveFromBlack)
    {
        for (var x = 0; x < Width; x++)
        {
            var off = rowOff + x;

            if (revealMask.Length > off && revealMask[off] != 0)
            {
                if ((tSolid && x >= tMin && x <= tMax) || toPixels[off] != backdrop[off])
                    overlayRgba[off] = packedPalette[toPixels[off]];
            }
            else if (dissolveFromBlack)
                overlayRgba[off] = packedPalette[0];
            else if ((fSolid && x >= fMin && x <= fMax) || fromPixels[off] != backdrop[off])
                overlayRgba[off] = packedPalette[fromPixels[off]];
        }
    }

    private static void ScanRowDiffSpan(
        Span<short> minX,
        Span<short> maxX,
        Span<bool> isSolid,
        int y,
        ReadOnlySpan<byte> srcRow,
        ReadOnlySpan<byte> bgRow)
    {
        var bestStart = -1;
        var bestEnd = -1;
        var bestDiffs = 0;
        var runStart = -1;
        var runDiffs = 0;
        var gap = 0;

        for (var x = 0; x < Width; x++)
        {
            if (srcRow[x] != bgRow[x])
            {
                if (runStart < 0)
                {
                    runStart = x;
                    runDiffs = 0;
                }

                runDiffs++;
                gap = 0;

                if (bestStart < 0 || (x - runStart) >= (bestEnd - bestStart))
                {
                    bestStart = runStart;
                    bestEnd = x;
                    bestDiffs = runDiffs;
                }
            }
            else if (runStart >= 0 && ++gap > 18)
            {
                runStart = -1;
            }
        }

        if (bestStart < 0)
            return;

        minX[y] = (short)bestStart;
        maxX[y] = (short)bestEnd;
        var spanWidth = bestEnd - bestStart + 1;
        isSolid[y] = spanWidth >= 16 && bestDiffs * 4 >= spanWidth * 3;
    }

    /// <summary>Packs 256 RGBA8 palette bytes into little-endian opaque <see cref="uint"/> entries.</summary>
    public static void PackPalette(ReadOnlySpan<byte> paletteRgba8, Span<uint> packedPalette)
    {
        for (var i = 0; i < 256; i++)
        {
            var off = i * 4;
            uint r = paletteRgba8[off];
            uint g = paletteRgba8[off + 1];
            uint b = paletteRgba8[off + 2];
            packedPalette[i] = r | (g << 8) | (b << 16) | 0xFF000000u;
        }
    }

    /// <summary>Packs transparent live viewport pixels (preserving opaque compass box when active).</summary>
    public static void PackLiveViewport(
        ReadOnlySpan<byte> pixels,
        ReadOnlySpan<uint> packedPalette,
        Span<uint> overlayRgba,
        int topY,
        bool hasCompassBox)
    {
        var limit = topY * Width;

        for (var i = 0; i < limit; i++)
        {
            var idx = pixels[i];
            overlayRgba[i] = idx != 0 ? packedPalette[idx] : 0u;
        }

        if (!hasCompassBox)
            return;

        var maxCompassY = Math.Min(13, topY - 1);

        for (var y = 7; y <= maxCompassY; y++)
        {
            var rowOff = y * Width;

            for (var x = 144; x <= 175; x++)
                overlayRgba[rowOff + x] = packedPalette[pixels[rowOff + x]];
        }
    }

    /// <summary>Packs an opaque bottom panel starting at row <paramref name="topY"/>.</summary>
    public static void PackOpaqueBottomPanel(
        ReadOnlySpan<byte> pixels, ReadOnlySpan<uint> packedPalette, Span<uint> overlayRgba, int topY)
    {
        for (var i = topY * Width; i < ClassicFramebuffer.PixelCount; i++)
            overlayRgba[i] = packedPalette[pixels[i]];
    }

    /// <summary>Packs an entire 320x200 indexed framebuffer as opaque RGBA8.</summary>
    public static void PackOpaqueFramebuffer(
        ReadOnlySpan<byte> pixels, ReadOnlySpan<uint> packedPalette, Span<uint> overlayRgba)
    {
        for (var i = 0; i < ClassicFramebuffer.PixelCount; i++)
            overlayRgba[i] = packedPalette[pixels[i]];
    }

    /// <summary>Samples the palette-synced stone color from the left HUD panel edge for widescreen side wings.</summary>
    public static Vec4 SampleWingTint(ReadOnlySpan<byte> sourcePixels, ReadOnlySpan<uint> packedPalette)
    {
        var packed = packedPalette[sourcePixels[164 * Width + 2]];
        var r = (packed & 255u) / 255f;
        var g = ((packed >> 8) & 255u) / 255f;
        var b = ((packed >> 16) & 255u) / 255f;
        var scale = MathF.Max(r, MathF.Max(g, b)) < 0.02f ? 0f : 0.72f;
        return new(r * scale, g * scale, b * scale, 1f);
    }
}
