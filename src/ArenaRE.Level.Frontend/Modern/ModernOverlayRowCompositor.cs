namespace ArenaRE;

/// <summary>Computes per-row UI diff spans and composites modal, steady subscreen, and two-buffer dissolve overlays.</summary>
internal static class ModernOverlayRowCompositor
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
        bool isDissolvingOut)
    {
        if (modalSource.Length < topY * Width || preModalWorld.Length < topY * Width)
            return;

        var hasMask = isDissolving && revealMask.Length >= topY * Width;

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

                if (!inSolidSpan && modalSource[off] == preModalWorld[off])
                    continue;

                if (hasMask)
                {
                    var revealed = revealMask[off] != 0;
                    var showModal = isDissolvingOut ? !revealed : revealed;

                    if (!showModal)
                        continue;
                }

                overlayRgba[off] = packedPalette[modalSource[off]];
            }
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

    /// <summary>Composites a two-buffer pixel dissolve (overlay-to-overlay or overlay-to-backdrop) onto <paramref name="overlayRgba"/>.</summary>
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
        int topY)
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

            if (fMax < fMin && tMax < tMin)
                continue;

            var fSolid = fromIsSolid[y];
            var tSolid = toIsSolid[y];
            var rowOff = y * Width;

            for (var x = 0; x < Width; x++)
            {
                var off = rowOff + x;
                var revealed = revealMask.Length > off && revealMask[off] != 0;

                if (revealed)
                {
                    var inTo = tSolid && x >= tMin && x <= tMax;

                    if (inTo || toPixels[off] != backdrop[off])
                        overlayRgba[off] = packedPalette[toPixels[off]];
                }
                else
                {
                    var inFrom = fSolid && x >= fMin && x <= fMax;

                    if (inFrom || fromPixels[off] != backdrop[off])
                        overlayRgba[off] = packedPalette[fromPixels[off]];
                }
            }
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
}
