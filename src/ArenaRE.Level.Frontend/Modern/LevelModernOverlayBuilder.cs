namespace ArenaRE;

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
    private readonly RowSpanBuffers fromSpans = new() { MinX = new short[HudTopY], MaxX = new short[HudTopY], IsSolid = new bool[HudTopY] };
    private readonly RowSpanBuffers toSpans = new() { MinX = new short[HudTopY], MaxX = new short[HudTopY], IsSolid = new bool[HudTopY] };

    /// <summary>Gets the packed 320x200 RGBA8 overlay buffer produced by the last build call.</summary>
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

        if (input.PresentOpaqueFramebuffer || (input.IsModalOpen && input.IsFullViewportModal && !input.IsDissolving))
        {
            PackOpaqueFramebuffer(input.SourceFramebuffer.Pixels);
            return SampleWingTint(input.SourceFramebuffer.Pixels);
        }

        var overlayPixels = overlayFb.Pixels;
        overlayPixels.Slice(0, HudTopY * Width).Clear();
        input.SourceFramebuffer.Pixels.Slice(HudTopY * Width).CopyTo(overlayPixels.Slice(HudTopY * Width));

        var notice = renderSettings.ActiveNoticeText;
        var hasCompassBox = !input.BlankViewport && input.DrawLiveOverlays && !input.HideCompass && hudRenderer.CompassVisible;
        var compassHeading = input.HideCompass ? -1 : compassHeadingSteps;

        if (!input.IsModalOpen && !input.IsDissolving)
        {
            if (!input.BlankViewport)
            {
                hudRenderer.DrawModernForegroundOverlay(
                    overlayFb, input.DrawLiveOverlays, input.DrawWeapon, input.PrePhysicsTile, compassHeading, notice);
            }
            else if (!string.IsNullOrEmpty(notice))
                hudRenderer.DrawNoticeBanner(overlayFb, notice);

            if (!string.IsNullOrEmpty(input.RestBannerText))
                hudRenderer.DrawRestBanner(overlayFb, input.RestBannerText);

            if (input.DrawCursor)
                hudRenderer.DrawCursorOverlay(overlayFb, input.CursorPos, input.CursorRegion);

            PackLiveViewport(overlayPixels, HudTopY, hasCompassBox);
            PackOpaqueBottomPanel(overlayPixels, HudTopY);
            return SampleWingTint(input.SourceFramebuffer.Pixels);
        }

        BuildModalOrDissolveOverlay(
            in input,
            modalSourcePixels,
            preModalWorldPixels,
            dissolveRevealMask,
            overlayPixels,
            compassHeading,
            notice,
            hasCompassBox);
        return SampleWingTint(input.SourceFramebuffer.Pixels);
    }

    /// <summary>Builds the 320x200 RGBA8 overlay for level-scoped 3D subscreens (NPC dialogue and building services).</summary>
    public Vec4 BuildSubscreen(
        in ModernSubscreenOverlayInput input,
        ReadOnlySpan<byte> cleanBackdropPixels,
        ReadOnlySpan<byte> dissolveFromPixels,
        ReadOnlySpan<byte> dissolveToPixels,
        ReadOnlySpan<byte> dissolveRevealMask,
        ReadOnlySpan<byte> paletteRgba8,
        int compassHeadingSteps,
        bool drawWeapon)
    {
        PackPalette(paletteRgba8);

        var topY = Math.Clamp(input.BottomPanelTopY, 0, HudTopY);
        var overlayPixels = overlayFb.Pixels;

        if (input.BlankViewport)
        {
            overlayRgba.AsSpan(0, topY * Width).Clear();
        }
        else
        {
            overlayPixels.Slice(0, topY * Width).Clear();
            hudRenderer.DrawModernForegroundOverlay(overlayFb, true, drawWeapon, null, compassHeadingSteps, string.Empty);
            PackLiveViewport(overlayPixels, topY, hudRenderer.CompassVisible);
        }

        if (input.HasForegroundDiff)
            CompositeSubscreenForeground(in input, cleanBackdropPixels, dissolveFromPixels, dissolveToPixels, dissolveRevealMask, topY);

        PackOpaqueBottomPanel(input.SourceFramebuffer.Pixels, topY);
        BlendNoticeAndCursor(overlayPixels, renderSettings.ActiveNoticeText, input.DrawCursor, input.CursorPos);
        return SampleWingTint(input.SourceFramebuffer.Pixels);
    }

    /// <summary>Builds a transparent 320x200 RGBA8 overlay containing only the first-person weapon or cast hands.</summary>
    public bool BuildWeaponOnly(ReadOnlySpan<byte> paletteRgba8, bool drawLiveOverlays, bool drawWeapon)
    {
        if (!drawWeapon && !hudRenderer.WillDrawSpellCastHandsThisTick && hudRenderer.SpellCastAnimTicks <= 0)
            return false;

        PackPalette(paletteRgba8);
        var overlayPixels = overlayFb.Pixels;
        overlayPixels.Clear();
        hudRenderer.DrawModernWeaponOnly(overlayFb, drawLiveOverlays);

        var anyDrawn = false;
        const int shiftRows = ClassicFramebuffer.Height - HudTopY;
        overlayRgba.AsSpan().Clear();

        for (var y = 0; y < HudTopY; y++)
        {
            var srcRow = y * Width;
            var dstRow = (y + shiftRows) * Width;

            for (var x = 0; x < Width; x++)
            {
                var idx = overlayPixels[srcRow + x];

                if (idx != 0)
                {
                    overlayRgba[dstRow + x] = packedPalette[idx];
                    anyDrawn = true;
                }
            }
        }

        return anyDrawn;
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
        if (!input.BlankViewport)
        {
            hudRenderer.DrawModernForegroundOverlay(
                overlayFb, input.DrawLiveOverlays, input.DrawWeapon, input.PrePhysicsTile, compassHeadingSteps, string.Empty);
        }

        if (!string.IsNullOrEmpty(input.RestBannerText))
            hudRenderer.DrawRestBanner(overlayFb, input.RestBannerText);

        PackLiveViewport(overlayPixels, HudTopY, hasCompassBox);
        ModernOverlayRowCompositor.ComputePerRowDiffSpans(toSpans.MinX, toSpans.MaxX, toSpans.IsSolid, modalSource, preModalWorld, HudTopY);
        ModernOverlayRowCompositor.CompositeModalRows(
            overlayRgba,
            packedPalette,
            toSpans.MinX,
            toSpans.MaxX,
            toSpans.IsSolid,
            modalSource,
            preModalWorld,
            revealMask,
            HudTopY,
            input.IsDissolving,
            input.IsDissolvingOut);
        PackOpaqueBottomPanel(input.SourceFramebuffer.Pixels, HudTopY);
        BlendNoticeAndCursor(overlayPixels, notice, input.DrawCursor, input.CursorPos);
    }

    private void CompositeSubscreenForeground(
        in ModernSubscreenOverlayInput input,
        ReadOnlySpan<byte> cleanBackdropPixels,
        ReadOnlySpan<byte> dissolveFromPixels,
        ReadOnlySpan<byte> dissolveToPixels,
        ReadOnlySpan<byte> dissolveRevealMask,
        int topY)
    {
        if (input.IsDissolving)
        {
            ModernOverlayRowCompositor.ComputePerRowDiffSpans(
                fromSpans.MinX, fromSpans.MaxX, fromSpans.IsSolid, dissolveFromPixels, cleanBackdropPixels, topY);
            ModernOverlayRowCompositor.ComputePerRowDiffSpans(
                toSpans.MinX, toSpans.MaxX, toSpans.IsSolid, dissolveToPixels, cleanBackdropPixels, topY);
            ModernOverlayRowCompositor.CompositeTwoBufferDissolveRows(
                overlayRgba,
                packedPalette,
                fromSpans.MinX,
                fromSpans.MaxX,
                fromSpans.IsSolid,
                toSpans.MinX,
                toSpans.MaxX,
                toSpans.IsSolid,
                dissolveFromPixels,
                dissolveToPixels,
                cleanBackdropPixels,
                dissolveRevealMask,
                topY);
            return;
        }

        var src = input.SourceFramebuffer.Pixels;
        ModernOverlayRowCompositor.ComputePerRowDiffSpans(toSpans.MinX, toSpans.MaxX, toSpans.IsSolid, src, cleanBackdropPixels, topY);
        ModernOverlayRowCompositor.CompositeSteadyRows(
            overlayRgba, packedPalette, toSpans.MinX, toSpans.MaxX, toSpans.IsSolid, src, cleanBackdropPixels, topY);
    }

    private void BlendNoticeAndCursor(Span<byte> overlayPixels, string notice, bool drawCursor, Vec2i cursorPos)
    {
        if (string.IsNullOrEmpty(notice) && !drawCursor)
            return;

        overlayPixels.Clear();

        if (!string.IsNullOrEmpty(notice))
            hudRenderer.DrawNoticeBanner(overlayFb, notice);

        if (drawCursor)
            hudRenderer.DrawCursorOverlay(overlayFb, cursorPos, -1);

        for (var i = 0; i < ClassicFramebuffer.PixelCount; i++)
        {
            var idx = overlayPixels[i];

            if (idx != 0)
                overlayRgba[i] = packedPalette[idx];
        }
    }

    private void PackLiveViewport(ReadOnlySpan<byte> pixels, int topY, bool hasCompassBox)
    {
        var limit = topY * Width;

        for (var i = 0; i < limit; i++)
        {
            var idx = pixels[i];
            overlayRgba[i] = idx != 0 ? packedPalette[idx] : 0u;
        }

        if (!hasCompassBox)
            return;

        var maxCompassY = Math.Min(CompassMaxY, topY - 1);

        for (var y = CompassMinY; y <= maxCompassY; y++)
        {
            var rowOff = y * Width;

            for (var x = CompassMinX; x <= CompassMaxX; x++)
                overlayRgba[rowOff + x] = packedPalette[pixels[rowOff + x]];
        }
    }

    private void PackOpaqueBottomPanel(ReadOnlySpan<byte> pixels, int topY)
    {
        var start = topY * Width;

        for (var i = start; i < ClassicFramebuffer.PixelCount; i++)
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

    private struct RowSpanBuffers
    {
        public short[] MinX;
        public short[] MaxX;
        public bool[] IsSolid;
    }
}
