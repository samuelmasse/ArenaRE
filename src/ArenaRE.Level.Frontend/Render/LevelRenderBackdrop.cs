namespace ArenaRE;

/// <summary>Renders the sky, lower animated water/lava chasm backdrop, fog overlay, weather, and hurt effects.</summary>
[Level]
public class LevelRenderBackdrop(
    WorldSession session,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelClassicSkyRenderer skyRenderer,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state,
    LevelRenderConfigState config)
{
    /// <summary>Draws the lower chasm or fog backdrop and the upper outdoor sky or submerged indoor fog fill.</summary>
    public void RenderUpperAndLowerBackdrop(ClassicFramebuffer framebuffer)
    {
        if (!state.Frame.World.IsOutdoor && state.TexCache.FloorAnimState != 1)
        {
            var renderCarry = session.State.Carryover.Render;
            renderCarry.CachedWaterShadeRow = 0;
            renderCarry.WaterBackdropCached = false;
            renderCarry.WaterFrame0OverflowOverlay = null;
        }

        var horizonY = state.Frame.Pose.HorizonY;
        RenderLowerBackdrop(framebuffer, horizonY);

        if (state.Frame.World.IsOutdoor)
        {
            if (config.Options.DosFrameCounter >= 0)
                skyRenderer.SetVolcanoFrameCounter((uint)config.Options.DosFrameCounter);

            skyRenderer.RenderSkyAndHorizon(
                framebuffer, horizonY, lightEngine.SuppressSkyGradientForStaleFog,
                config.DeferOutdoorLightToPostRender, lightEngine.PreserveDrawPageForStaleFog);
        }
        else if (state.Frame.Pose.EyeHeight < 0)
        {
            rasterizer.FillRect(
                framebuffer, 0, 0, LevelRenderConstants.ViewportWidth, horizonY + 1, state.Frame.World.FogFillColor);
        }
    }

    private void RenderLowerBackdrop(ClassicFramebuffer framebuffer, int horizonY)
    {
        var lowerHeight = LevelRenderConstants.ViewportHeight - horizonY;
        state.TexCache.LastBackdropChasmKind = 0;

        if (lowerHeight <= 0)
            return;

        var chasmBackdropKind = state.TexCache.FloorAnimState switch
        {
            0 => (byte)0,
            1 => LevelRenderConstants.ChasmWaterKind,
            _ => state.Frame.World.IsOutdoor ? LevelRenderConstants.ChasmWaterKind : LevelRenderConstants.ChasmLavaKind,
        };

        if (chasmBackdropKind != 0 && DrawAnimatedChasmBackdrop(framebuffer, chasmBackdropKind, horizonY))
        {
            state.TexCache.LastBackdropChasmKind =
                chasmBackdropKind == LevelRenderConstants.ChasmLavaKind ? (byte)2 : (byte)1;
            return;
        }

        rasterizer.FillRect(
            framebuffer, 0, horizonY, LevelRenderConstants.ViewportWidth, lowerHeight, state.Frame.World.FogFillColor);
    }

    /// <summary>Applies post-world fog overlay, outdoor precipitation streaks/flakes, and hurt-flash effects.</summary>
    public void RenderPostAtmosphericAndHurtPasses(ClassicFramebuffer framebuffer)
    {
        if (state.Frame.World.IsOutdoor)
            skyRenderer.RenderWeatherOverlay(framebuffer);

        lightEngine.IsFogOverlayAppliedOnDrawPage = false;

        if (!config.Options.DeferFogOverlayToPostPhysics && lightEngine.IsFogOverlayActive)
            lightEngine.ApplyFogOverlay(framebuffer, LevelRenderConstants.ViewportHeight - 1);

        skyRenderer.ApplyHurtAndShake(framebuffer, !config.Options.DeferViewShakeToPresent);
    }

    private bool DrawAnimatedChasmBackdrop(ClassicFramebuffer framebuffer, byte chasmKind, int horizonY)
    {
        var renderCarry = session.State.Carryover.Render;
        var nextFrame = (renderCarry.ChasmAnimFrame + 1) % LevelTextureBank.ChasmAnimFrameCount;
        renderCarry.ChasmAnimFrame = nextFrame;
        var src = chasmKind == LevelRenderConstants.ChasmLavaKind
            ? textures.GetLavaBackdropFrame(nextFrame)
            : textures.GetWaterBackdropFrame(nextFrame);

        if (src == null || src.Length < LevelRenderConstants.ViewportWidth)
            return false;

        var rowsToCopy = Math.Min((LevelRenderConstants.ViewportHeight - 1) - horizonY, src.Length / LevelRenderConstants.ViewportWidth);

        if (rowsToCopy <= 0)
            return false;

        if (chasmKind == LevelRenderConstants.ChasmLavaKind)
        {
            renderCarry.CachedWaterShadeRow = 0;
            renderCarry.WaterBackdropCached = false;
            renderCarry.WaterFrame0OverflowOverlay = null;
        }

        var waterShadeRow = ResolveWaterShadeRow(chasmKind, renderCarry.CachedWaterShadeRow);
        var pixels = framebuffer.Pixels;
        var dstOff = horizonY * LevelRenderConstants.ViewportWidth;
        var totalPixels = rowsToCopy * LevelRenderConstants.ViewportWidth;
        CopyChasmBackdropPixels(pixels, src, dstOff, totalPixels, waterShadeRow);

        if (chasmKind == LevelRenderConstants.ChasmWaterKind
            && nextFrame == 0
            && renderCarry.WaterFrame0OverflowOverlay != null
            && renderCarry.WaterFrame0OverflowOverlay.Length > 0)
        {
            var copyLen = Math.Min(renderCarry.WaterFrame0OverflowOverlay.Length, totalPixels);
            renderCarry.WaterFrame0OverflowOverlay.AsSpan(0, copyLen).CopyTo(pixels.Slice(dstOff, copyLen));
        }

        return true;
    }

    private static int ResolveWaterShadeRow(byte chasmKind, int cachedWaterShadeRow) =>
        chasmKind == LevelRenderConstants.ChasmWaterKind ? cachedWaterShadeRow : 0;

    private void CopyChasmBackdropPixels(Span<byte> pixels, byte[] src, int dstOff, int totalPixels, int waterShadeRow)
    {
        var lightTable = state.Frame.World.LightTable;

        if (waterShadeRow <= 0 || lightTable == null)
        {
            src.AsSpan(0, totalPixels).CopyTo(pixels.Slice(dstOff, totalPixels));
            return;
        }

        var lut = lightTable.EmsEntries;
        var shadeRow = Math.Clamp(waterShadeRow, 0, lightTable.RowCount - 1);
        var lutOff = shadeRow * LightTable.Columns;

        for (var i = 0; i < totalPixels; i++)
            pixels[dstOff + i] = lut[lutOff + src[i]];
    }
}
