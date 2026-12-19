namespace ArenaRE;

/// <summary>Inputs for assembling the Modern 320x200 transparent HUD, weapon, modal, dissolve, and cursor overlay texture.</summary>
public readonly record struct ModernOverlayFrameInput(
    ClassicFramebuffer SourceFramebuffer,
    Vec2i CursorPos,
    int CursorRegion,
    bool DrawLiveOverlays,
    bool DrawWeapon,
    bool DrawCursor,
    bool IsModalOpen,
    bool IsFullViewportModal,
    bool IsDissolving,
    bool IsDissolvingOut,
    bool BlankViewport,
    Vec2i? PrePhysicsTile);

/// <summary>Assembles a crisp 320x200 RGBA8 overlay (transparent 3D viewport, opaque HUD bar, weapon, modals, and dissolves).</summary>
[Level]
public class LevelModernOverlayBuilder(
    AppRenderSettings renderSettings,
    LevelClassicHudRenderer hudRenderer)
{
    private const int Width = ClassicFramebuffer.Width;
    private const int HudTopY = LevelClassicHudRenderer.HudTopY;
    private const int CompassMinX = 144;
    private const int CompassMaxX = 175;
    private const int CompassMinY = 7;
    private const int CompassMaxY = 13;

    private readonly ClassicFramebuffer overlayFb = new();
    private readonly uint[] overlayRgba = new uint[ClassicFramebuffer.PixelCount];
    private readonly uint[] packedPalette = new uint[256];
    private readonly short[] rowMinX = new short[HudTopY];
    private readonly short[] rowMaxX = new short[HudTopY];
    private readonly bool[] rowIsSolid = new bool[HudTopY];

    /// <summary>Gets the packed 320x200 RGBA8 overlay buffer produced by the last <see cref="Build"/> call.</summary>
    public ReadOnlySpan<uint> OverlayRgba => overlayRgba;

    /// <summary>Builds the 320x200 RGBA8 overlay and returns the palette-synced stone color for widescreen HUD wings.</summary>
    public Vec4 Build(
        in ModernOverlayFrameInput input,
        ReadOnlySpan<byte> modalSourcePixels,
        ReadOnlySpan<byte> preModalWorldPixels,
        ReadOnlySpan<byte> dissolveRevealMask,
        ReadOnlySpan<byte> paletteRgba8,
        int compassHeadingSteps)
    {
        PackPalette(paletteRgba8);

        if (input.IsModalOpen && input.IsFullViewportModal && !input.IsDissolving)
        {
            PackOpaqueFramebuffer(input.SourceFramebuffer.Pixels);
            return SampleWingTint(input.SourceFramebuffer.Pixels);
        }

        var overlayPixels = overlayFb.Pixels;
        overlayPixels.Slice(0, HudTopY * Width).Clear();
        input.SourceFramebuffer.Pixels.Slice(HudTopY * Width).CopyTo(overlayPixels.Slice(HudTopY * Width));

        var notice = renderSettings.ActiveNoticeText;
        var hasCompassBox = input.DrawLiveOverlays && hudRenderer.CompassVisible;

        if (!input.IsModalOpen && !input.IsDissolving)
        {
            hudRenderer.DrawModernForegroundOverlay(
                overlayFb, input.DrawLiveOverlays, input.DrawWeapon, input.PrePhysicsTile, compassHeadingSteps, notice);

            if (input.DrawCursor)
                hudRenderer.DrawCursorOverlay(overlayFb, input.CursorPos, input.CursorRegion);

            PackLiveOverlay(overlayPixels, hasCompassBox);
            return SampleWingTint(input.SourceFramebuffer.Pixels);
        }

        BuildModalOrDissolveOverlay(
            in input,
            modalSourcePixels,
            preModalWorldPixels,
            dissolveRevealMask,
            overlayPixels,
            compassHeadingSteps,
            notice,
            hasCompassBox);
        return SampleWingTint(input.SourceFramebuffer.Pixels);
    }

    private void BuildModalOrDissolveOverlay(
        in ModernOverlayFrameInput input,
        ReadOnlySpan<byte> modalSource,
        ReadOnlySpan<byte> preModalWorld,
        ReadOnlySpan<byte> revealMask,
        Span<byte> overlayPixels,
        int compassHeadingSteps,
        string notice,
        bool hasCompassBox)
    {
        hudRenderer.DrawModernForegroundOverlay(
            overlayFb, input.DrawLiveOverlays, input.DrawWeapon, input.PrePhysicsTile, compassHeadingSteps, string.Empty);
        PackLiveOverlay(overlayPixels, hasCompassBox);

        ComputePerRowDiffSpans(modalSource, preModalWorld);
        CompositeModalRows(in input, modalSource, preModalWorld, revealMask);

        if (!string.IsNullOrEmpty(notice) || input.DrawCursor)
        {
            overlayPixels.Slice(0, HudTopY * Width).Clear();

            if (!string.IsNullOrEmpty(notice))
                hudRenderer.DrawNoticeBanner(overlayFb, notice);

            if (input.DrawCursor)
                hudRenderer.DrawCursorOverlay(overlayFb, input.CursorPos, -1);

            BlendTopForeground(overlayPixels);
        }

        var hudSrc = input.SourceFramebuffer.Pixels;

        for (var i = HudTopY * Width; i < ClassicFramebuffer.PixelCount; i++)
            overlayRgba[i] = packedPalette[hudSrc[i]];
    }

    private void CompositeModalRows(
        in ModernOverlayFrameInput input,
        ReadOnlySpan<byte> modalSource,
        ReadOnlySpan<byte> preModalWorld,
        ReadOnlySpan<byte> revealMask)
    {
        if (modalSource.Length < HudTopY * Width || preModalWorld.Length < HudTopY * Width)
            return;

        var hasMask = input.IsDissolving && revealMask.Length >= HudTopY * Width;

        for (var y = 0; y < HudTopY; y++)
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
                    var showModal = input.IsDissolvingOut ? !revealed : revealed;

                    if (!showModal)
                        continue;
                }

                overlayRgba[off] = packedPalette[modalSource[off]];
            }
        }
    }

    private void BlendTopForeground(ReadOnlySpan<byte> pixels)
    {
        var hudStart = HudTopY * Width;

        for (var i = 0; i < hudStart; i++)
        {
            var idx = pixels[i];

            if (idx != 0)
                overlayRgba[i] = packedPalette[idx];
        }
    }

    private void PackLiveOverlay(ReadOnlySpan<byte> pixels, bool hasCompassBox)
    {
        var hudStart = HudTopY * Width;

        for (var i = 0; i < hudStart; i++)
        {
            var idx = pixels[i];
            overlayRgba[i] = idx != 0 ? packedPalette[idx] : 0u;
        }

        if (hasCompassBox)
        {
            for (var y = CompassMinY; y <= CompassMaxY; y++)
            {
                var rowOff = y * Width;

                for (var x = CompassMinX; x <= CompassMaxX; x++)
                    overlayRgba[rowOff + x] = packedPalette[pixels[rowOff + x]];
            }
        }

        for (var i = hudStart; i < ClassicFramebuffer.PixelCount; i++)
            overlayRgba[i] = packedPalette[pixels[i]];
    }

    private void PackOpaqueFramebuffer(ReadOnlySpan<byte> pixels)
    {
        for (var i = 0; i < ClassicFramebuffer.PixelCount; i++)
            overlayRgba[i] = packedPalette[pixels[i]];
    }

    private void PackPalette(ReadOnlySpan<byte> paletteRgba8)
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

    private Vec4 SampleWingTint(ReadOnlySpan<byte> sourcePixels)
    {
        var sampleIdx = sourcePixels[164 * Width + 2];
        var packed = packedPalette[sampleIdx];
        var r = (packed & 255u) / 255f;
        var g = ((packed >> 8) & 255u) / 255f;
        var b = ((packed >> 16) & 255u) / 255f;
        var scale = MathF.Max(r, MathF.Max(g, b)) < 0.02f ? 0f : 0.72f;
        return new(r * scale, g * scale, b * scale, 1f);
    }

    private void ComputePerRowDiffSpans(ReadOnlySpan<byte> modalSource, ReadOnlySpan<byte> preModalWorld)
    {
        for (var y = 0; y < HudTopY; y++)
        {
            rowMinX[y] = Width;
            rowMaxX[y] = -1;
            rowIsSolid[y] = false;
        }

        if (modalSource.Length < HudTopY * Width || preModalWorld.Length < HudTopY * Width)
            return;

        for (var y = 0; y < HudTopY; y++)
            ScanRowDiffSpan(y, modalSource.Slice(y * Width, Width), preModalWorld.Slice(y * Width, Width));
    }

    private void ScanRowDiffSpan(int y, ReadOnlySpan<byte> srcRow, ReadOnlySpan<byte> bgRow)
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

        rowMinX[y] = (short)bestStart;
        rowMaxX[y] = (short)bestEnd;
        var spanWidth = bestEnd - bestStart + 1;
        rowIsSolid[y] = spanWidth >= 16 && bestDiffs * 4 >= spanWidth * 3;
    }
}
