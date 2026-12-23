namespace ArenaRE;

/// <summary>Assembles a crisp 320x200 RGBA8 overlay (transparent 3D viewport, opaque HUD bar, weapon, modals, and dissolves).</summary>
[Level]
public class LevelModernOverlayBuilder(
    AppRenderSettings renderSettings,
    LevelClassicHudRenderer hudRenderer)
{
    private const int Width = ClassicFramebuffer.Width;
    private const int HudTopY = LevelClassicHudRenderer.HudTopY;
    private const int CursorSize = (int)AppModernOverlayPresenter.CursorTextureSize;

    private readonly ClassicFramebuffer overlayFb = new();
    private readonly uint[] overlayRgba = new uint[ClassicFramebuffer.PixelCount];
    private readonly uint[] cursorRgba = new uint[CursorSize * CursorSize];
    private readonly uint[] packedPalette = new uint[256];
    private readonly RowSpanBuffers fromSpans = new() { MinX = new short[HudTopY], MaxX = new short[HudTopY], IsSolid = new bool[HudTopY] };
    private readonly RowSpanBuffers toSpans = new() { MinX = new short[HudTopY], MaxX = new short[HudTopY], IsSolid = new bool[HudTopY] };

    /// <summary>Gets the packed 320x200 RGBA8 overlay buffer produced by the last build call.</summary>
    public ReadOnlySpan<uint> OverlayRgba => overlayRgba;

    /// <summary>Gets the packed 32x32 RGBA8 floating cursor buffer produced by <see cref="BuildCursorOverlay"/>.</summary>
    public ReadOnlySpan<uint> CursorRgba => cursorRgba;

    /// <summary>Builds the 320x200 RGBA8 overlay and returns the palette-synced stone color for widescreen HUD wings.</summary>
    public Vec4 Build(
        in ModernOverlayFrameInput input,
        ReadOnlySpan<byte> modalSourcePixels,
        ReadOnlySpan<byte> preModalWorldPixels,
        ReadOnlySpan<byte> dissolveSourcePixels,
        ReadOnlySpan<byte> dissolveRevealMask,
        ReadOnlySpan<byte> paletteRgba8,
        int compassHeadingSteps) =>
        Build(
            in input,
            modalSourcePixels,
            preModalWorldPixels,
            dissolveSourcePixels,
            dissolveRevealMask,
            paletteRgba8,
            compassHeadingSteps,
            false);

    /// <summary>Builds the 320x200 RGBA8 overlay with optional cursor suppression when a floating widescreen cursor is used.</summary>
    public Vec4 Build(
        in ModernOverlayFrameInput input,
        ReadOnlySpan<byte> modalSourcePixels,
        ReadOnlySpan<byte> preModalWorldPixels,
        ReadOnlySpan<byte> dissolveSourcePixels,
        ReadOnlySpan<byte> dissolveRevealMask,
        ReadOnlySpan<byte> paletteRgba8,
        int compassHeadingSteps,
        bool suppressBakedCursor)
    {
        ModernOverlayRowCompositor.PackPalette(paletteRgba8, packedPalette);

        if (input.PresentOpaqueFramebuffer || (input.IsModalOpen && input.IsFullViewportModal && !input.IsDissolving))
        {
            ModernOverlayRowCompositor.PackOpaqueFramebuffer(input.SourceFramebuffer.Pixels, packedPalette, overlayRgba);
            return ModernOverlayRowCompositor.SampleWingTint(input.SourceFramebuffer.Pixels, packedPalette);
        }

        var overlayPixels = overlayFb.Pixels;
        overlayPixels.Slice(0, HudTopY * Width).Clear();
        input.SourceFramebuffer.Pixels.Slice(HudTopY * Width).CopyTo(overlayPixels.Slice(HudTopY * Width));

        var notice = renderSettings.ActiveNoticeText;
        var allowForeground = !input.BlankViewport || (!input.IsModalOpen && !input.IsDissolving && input.DrawLiveOverlays);
        var hasCompassBox = allowForeground && input.DrawLiveOverlays && !input.HideCompass && hudRenderer.CompassVisible;
        var compassHeading = input.HideCompass ? -1 : compassHeadingSteps;
        var bakeCursor = input.DrawCursor && !suppressBakedCursor;

        if (!input.IsModalOpen && !input.IsDissolving)
        {
            if (allowForeground)
            {
                hudRenderer.DrawModernForegroundOverlay(
                    overlayFb, input.DrawLiveOverlays, input.DrawWeapon, input.PrePhysicsTile, compassHeading, notice);
            }
            else if (!string.IsNullOrEmpty(notice))
                hudRenderer.DrawNoticeBanner(overlayFb, notice);

            if (!string.IsNullOrEmpty(input.RestBannerText))
                hudRenderer.DrawRestBanner(overlayFb, input.RestBannerText);

            if (bakeCursor)
                hudRenderer.DrawCursorOverlay(overlayFb, input.CursorPos, input.CursorRegion);

            ModernOverlayRowCompositor.PackLiveViewport(overlayPixels, packedPalette, overlayRgba, HudTopY, hasCompassBox);
            ModernOverlayRowCompositor.PackOpaqueBottomPanel(overlayPixels, packedPalette, overlayRgba, HudTopY);
            return ModernOverlayRowCompositor.SampleWingTint(input.SourceFramebuffer.Pixels, packedPalette);
        }

        BuildModalOrDissolveOverlay(
            in input,
            modalSourcePixels,
            preModalWorldPixels,
            dissolveSourcePixels,
            dissolveRevealMask,
            overlayPixels,
            compassHeading,
            notice,
            hasCompassBox,
            bakeCursor);
        return ModernOverlayRowCompositor.SampleWingTint(input.SourceFramebuffer.Pixels, packedPalette);
    }

    /// <summary>Renders the classic directional or sword cursor into the 32x32 RGBA8 buffer at <paramref name="cursorY"/>.</summary>
    public bool BuildCursorOverlay(int cursorY, int cursorRegion)
    {
        cursorRgba.AsSpan().Clear();

        if ((uint)cursorY >= (uint)ClassicFramebuffer.Height)
            return false;

        var maxRows = Math.Min(CursorSize, ClassicFramebuffer.Height - cursorY);
        var overlayPixels = overlayFb.Pixels;

        for (var y = 0; y < maxRows; y++)
            overlayPixels.Slice((cursorY + y) * Width, CursorSize).Clear();

        hudRenderer.DrawCursorOverlay(overlayFb, new(0, cursorY), cursorRegion);
        var anyDrawn = false;

        for (var y = 0; y < maxRows; y++)
        {
            var srcRow = (cursorY + y) * Width;
            var dstRow = y * CursorSize;

            for (var x = 0; x < CursorSize; x++)
            {
                var idx = overlayPixels[srcRow + x];

                if (idx != 0)
                {
                    cursorRgba[dstRow + x] = packedPalette[idx];
                    anyDrawn = true;
                }
            }
        }

        return anyDrawn;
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
        ModernOverlayRowCompositor.PackPalette(paletteRgba8, packedPalette);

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
            ModernOverlayRowCompositor.PackLiveViewport(overlayPixels, packedPalette, overlayRgba, topY, hudRenderer.CompassVisible);
        }

        if (input.HasForegroundDiff)
            CompositeSubscreenForeground(in input, cleanBackdropPixels, dissolveFromPixels, dissolveToPixels, dissolveRevealMask, topY);

        ModernOverlayRowCompositor.PackOpaqueBottomPanel(input.SourceFramebuffer.Pixels, packedPalette, overlayRgba, topY);
        BlendNoticeAndCursor(overlayPixels, renderSettings.ActiveNoticeText, input.DrawCursor, input.CursorPos);
        return ModernOverlayRowCompositor.SampleWingTint(input.SourceFramebuffer.Pixels, packedPalette);
    }

    /// <summary>Builds a transparent 320x200 RGBA8 overlay containing only the first-person weapon or cast hands.</summary>
    public bool BuildWeaponOnly(ReadOnlySpan<byte> paletteRgba8, bool drawLiveOverlays, bool drawWeapon)
    {
        if (!drawWeapon && !hudRenderer.WillDrawSpellCastHandsThisTick && hudRenderer.SpellCastAnimTicks <= 0)
            return false;

        ModernOverlayRowCompositor.PackPalette(paletteRgba8, packedPalette);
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
        ReadOnlySpan<byte> dissolveSource,
        ReadOnlySpan<byte> revealMask,
        Span<byte> overlayPixels,
        int compassHeadingSteps,
        string notice,
        bool hasCompassBox,
        bool bakeCursor)
    {
        if (!input.BlankViewport)
        {
            hudRenderer.DrawModernForegroundOverlay(
                overlayFb, input.DrawLiveOverlays, input.DrawWeapon, input.PrePhysicsTile, compassHeadingSteps, string.Empty);
        }

        if (!string.IsNullOrEmpty(input.RestBannerText))
            hudRenderer.DrawRestBanner(overlayFb, input.RestBannerText);

        ModernOverlayRowCompositor.PackLiveViewport(overlayPixels, packedPalette, overlayRgba, HudTopY, hasCompassBox);
        ModernOverlayRowCompositor.ComputePerRowDiffSpans(toSpans.MinX, toSpans.MaxX, toSpans.IsSolid, modalSource, preModalWorld, HudTopY);

        if (input.IsDissolving && !input.IsDissolvingOut && !input.DissolveFromBlack && dissolveSource.Length >= HudTopY * Width)
        {
            ModernOverlayRowCompositor.ComputePerRowDiffSpans(
                fromSpans.MinX, fromSpans.MaxX, fromSpans.IsSolid, dissolveSource, preModalWorld, HudTopY);
            ModernOverlayRowCompositor.CompositeTwoBufferDissolveRows(
                overlayRgba,
                packedPalette,
                fromSpans.MinX,
                fromSpans.MaxX,
                fromSpans.IsSolid,
                toSpans.MinX,
                toSpans.MaxX,
                toSpans.IsSolid,
                dissolveSource,
                modalSource,
                preModalWorld,
                revealMask,
                HudTopY,
                false);
        }
        else
        {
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
                input.IsDissolvingOut,
                input.DissolveFromBlack);
        }

        ModernOverlayRowCompositor.PackOpaqueBottomPanel(input.SourceFramebuffer.Pixels, packedPalette, overlayRgba, HudTopY);
        BlendNoticeAndCursor(overlayPixels, notice, bakeCursor, input.CursorPos);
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
                topY,
                input.DissolveFromBlack);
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

    private struct RowSpanBuffers
    {
        public short[] MinX;
        public short[] MaxX;
        public bool[] IsSolid;
    }
}
