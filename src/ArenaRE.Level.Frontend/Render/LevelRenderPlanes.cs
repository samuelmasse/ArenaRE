namespace ArenaRE;

/// <summary>Renders projected floor and indoor ceiling plane scanlines using precomputed row UV span tables.</summary>
[Level]
public class LevelRenderPlanes(
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state,
    LevelRenderRowTableBuilder rowTables)
{
    private const int CeilingSkipLightEyeHeight = 50;

    /// <summary>Builds row tables for the current camera pose.</summary>
    public void BuildRowTables() => rowTables.BuildRowTables();

    /// <summary>Projects <paramref name="cursorPos"/> below the horizon onto its world floor map tile.</summary>
    public bool TryPickFloorTileAt(Vec2i cursorPos, out Vec2i tile) =>
        rowTables.TryPickFloorTileAt(cursorPos, out tile);

    /// <summary>Draws the indoor horizon band, textured floor scanlines, and optional indoor ceiling scanlines.</summary>
    public void RenderHorizontalPlanes(ClassicFramebuffer framebuffer)
    {
        state.TexCache.LastFrameFloorUsedClearLightTable = false;

        if (state.Frame.Pose.EyeHeight <= 0)
            return;

        if (!state.Frame.Light.IsFullDaylight && !state.Frame.World.IsOutdoor)
        {
            var bandTop = Math.Max(0, state.Frame.Pose.HorizonY - LevelRenderConstants.HorizonBandSkipRows);
            var bandBot = Math.Min(
                LevelRenderConstants.ViewportHeight - 1,
                state.Frame.Pose.HorizonY + LevelRenderConstants.HorizonBandSkipRows - 1);
            rasterizer.FillRect(
                framebuffer,
                0,
                bandTop,
                LevelRenderConstants.ViewportWidth,
                bandBot - bandTop + 1,
                state.Frame.World.FogFillColor);
        }

        RenderFloorPlaneRows(framebuffer);

        if (!lightEngine.IsOutdoor && lightEngine.LevelFogFlags != 0)
        {
            state.TexCache.LastFrameFloorUsedClearLightTable =
                ReferenceEquals(state.Frame.World.LightTable, lightEngine.NormalLightTable);
            lightEngine.StepOutdoorFog(framebuffer, true, state.Frame.Pose.HorizonY);
            state.Frame.World.LightTable = lightEngine.ActiveLightTable;
            state.Frame.World.FogFillColor = lightEngine.FogFillColor;
            state.Frame.Light.IsFullDaylight = lightEngine.IsFullDaylight;
            return;
        }

        if (grid.Meta.HasCeiling)
            RenderCeilingPlaneRows(framebuffer);
    }

    private void RenderFloorPlaneRows(ClassicFramebuffer framebuffer)
    {
        var horizonSkip = !state.Frame.Light.IsFullDaylight && !state.Frame.World.IsOutdoor
            ? LevelRenderConstants.HorizonBandSkipRows
            : 0;
        var startY = state.Frame.Pose.HorizonY + horizonSkip;
        var endY = LevelRenderConstants.ViewportHeight - 1;

        if (startY >= endY)
            return;

        var pixels = framebuffer.Pixels;
        var originU = (uint)(state.Frame.Pose.CamX >> 1) << 16;
        var originV = (uint)(state.Frame.Pose.CamZ >> 1) << 16;
        var lightTable = state.Frame.World.LightTable;
        var useLighting = !state.Frame.Light.IsFullDaylight && lightTable != null;
        var floorRowTable = state.Rows.FloorRowTable;
        state.Rows.LastFloorRowEndShade88 = -1;

        for (var y = startY; y < endY; y++)
        {
            var tableIdx = y - state.Frame.Pose.HorizonY;

            if ((uint)tableIdx >= (uint)floorRowTable.Length)
                break;

            var span = floorRowTable[tableIdx];
            var startU = originU + ((uint)(ushort)span.LeftU << 16);
            var startV = originV + ((uint)(ushort)span.LeftV << 16);
            var deltaU = (short)((ushort)span.RightU - (ushort)span.LeftU);
            var deltaV = (short)((ushort)span.RightV - (ushort)span.LeftV);
            var stepU2 = (uint)((int)((uint)(ushort)deltaU << 16) / LevelRenderConstants.ViewportWidth) << 1;
            var stepV2 = (uint)((int)((uint)(ushort)deltaV << 16) / LevelRenderConstants.ViewportWidth) << 1;
            var dst = y * LevelRenderConstants.ViewportWidth;

            if (!useLighting)
            {
                DrawUnshadedFloorRow(pixels, dst, startU, startV, stepU2, stepV2);
                continue;
            }

            lightEngine.ComputeRowLightsDos(
                state.Frame.Pose.CamX,
                state.Frame.Pose.CamZ,
                span.LeftU,
                span.LeftV,
                span.RightU,
                span.RightV,
                state.Rows.RowLightsScratch);

            if (tableIdx == state.Rows.ActiveFloorRowCount - 1)
                state.Rows.LastFloorRowEndShade88 = state.Rows.RowLightsScratch[8];

            DrawShadedFloorRow(pixels, dst, startU, startV, stepU2, stepV2, lightTable!);
        }
    }

    private void DrawUnshadedFloorRow(Span<byte> pixels, int dst, uint curU, uint curV, uint stepU2, uint stepV2)
    {
        var floorPlane = grid.FloorPlane;
        const int totalPairs = LevelRenderConstants.ViewportWidth >> 1;

        for (var p = 0; p < totalPairs; p++)
        {
            curU += stepU2;
            curV += stepV2;
            var intU = (short)(curU >> 16);
            var intV = (short)(curV >> 16);
            var cellIdx = (((intV >> 6) << 7) + (intU >> 6)) & 0x3FFF;
            var floorHi = floorPlane[cellIdx] >> 8;

            if (floorHi < 0x0C)
            {
                var tex = textures.GetTexture64(floorHi + 1);

                if (tex != null)
                {
                    var texel = tex[((intU & 63) << 6) | (intV & 63)];
                    pixels[dst] = texel;
                    pixels[dst + 1] = texel;
                }
            }

            dst += 2;
        }
    }

    private void DrawShadedFloorRow(
        Span<byte> pixels,
        int dst,
        uint curU,
        uint curV,
        uint stepU2,
        uint stepV2,
        LightTable lightTable)
    {
        var floorPlane = grid.FloorPlane;
        var lut = lightTable.EmsEntries;
        var maxRow = lightTable.RowCount - 1;
        const int pairsPerSeg = (LevelRenderConstants.ViewportWidth >> 3) >> 1;
        const int lightDivisor = (LevelRenderConstants.ViewportWidth - 1) >> 4;
        var rowLights = state.Rows.RowLightsScratch;

        for (var seg = 0; seg < 8; seg++)
        {
            var r0 = Math.Clamp(rowLights[seg] >> 8, 0, maxRow);
            var r1 = Math.Clamp(rowLights[seg + 1] >> 8, 0, maxRow);
            var shadeFp = (ushort)((r0 << 8) | 0x0010);
            var nextShade = (ushort)((r1 << 8) | 0x0010);
            var shadeStep = (ushort)(short)((short)(nextShade - shadeFp) / lightDivisor);

            for (var p = 0; p < pairsPerSeg; p++)
            {
                curU += stepU2;
                curV += stepV2;
                var intU = (short)(curU >> 16);
                var intV = (short)(curV >> 16);
                var cellIdx = (((intV >> 6) << 7) + (intU >> 6)) & 0x3FFF;
                var floorHi = floorPlane[cellIdx] >> 8;

                if (floorHi < 0x0C)
                {
                    var tex = textures.GetTexture64(floorHi + 1);

                    if (tex != null)
                    {
                        var texel = tex[((intU & 63) << 6) | (intV & 63)];
                        var shadeRow = Math.Clamp(shadeFp >> 8, 0, maxRow);
                        var shaded = lut[shadeRow * LightTable.Columns + texel];
                        pixels[dst] = shaded;
                        pixels[dst + 1] = shaded;
                    }
                }

                dst += 2;
                shadeFp = (ushort)(shadeFp + shadeStep);
            }
        }
    }

    private void RenderCeilingPlaneRows(ClassicFramebuffer framebuffer)
    {
        var ceilTex = textures.GetCeilingTexture64() ?? textures.GetTexture64(1);

        if (ceilTex == null || ceilTex.Length < LevelRasterConstants.TexturePixelCount)
            return;

        var horizonSkip = !state.Frame.Light.IsFullDaylight && !state.Frame.World.IsOutdoor
            ? LevelRenderConstants.HorizonBandSkipRows
            : 0;
        var startY = state.Frame.Pose.HorizonY - horizonSkip;

        if (startY < 0)
            return;

        var originU = (int)((uint)(state.Frame.Pose.CamX >> 1) << 16);
        var originV = (int)((uint)(state.Frame.Pose.CamZ >> 1) << 16);
        var ceilRowTable = state.Rows.CeilRowTable;

        for (var y = startY; y >= 0; y--)
        {
            var tableIdx = state.Frame.Pose.HorizonY - y;

            if ((uint)tableIdx >= (uint)ceilRowTable.Length)
                break;

            DrawCeilingRow(framebuffer, ceilTex, ceilRowTable, y, tableIdx, originU, originV);
        }
    }

    private void DrawCeilingRow(
        ClassicFramebuffer framebuffer,
        byte[] ceilTex,
        RowSpanEntry[] ceilRowTable,
        int y,
        int tableIdx,
        int originU,
        int originV)
    {
        var span = ceilRowTable[tableIdx];
        var startU = originU + (int)((uint)(ushort)span.LeftU << 16);
        var startV = originV + (int)((uint)(ushort)span.LeftV << 16);
        var deltaU = (short)((ushort)span.RightU - (ushort)span.LeftU);
        var deltaV = (short)((ushort)span.RightV - (ushort)span.LeftV);
        var stepU = (int)((uint)(ushort)deltaU << 16) / LevelRenderConstants.ViewportWidth;
        var stepV = (int)((uint)(ushort)deltaV << 16) / LevelRenderConstants.ViewportWidth;
        var nextRowStartShade88 = -1;
        var seg0StartShadeOverride88 = -1;

        if (!state.Frame.Light.IsFullDaylight)
        {
            var nextIdx = tableIdx + 1;

            if (state.Frame.Pose.EyeHeight == CeilingSkipLightEyeHeight)
            {
                if (tableIdx < state.Rows.ActiveFloorRowCount)
                {
                    var lightSpan = state.Rows.FloorRowTable[tableIdx];
                    lightEngine.ComputeRowLightsDos(
                        state.Frame.Pose.CamX,
                        state.Frame.Pose.CamZ,
                        lightSpan.LeftU,
                        lightSpan.LeftV,
                        lightSpan.RightU,
                        lightSpan.RightV,
                        state.Rows.RowLightsScratch);
                }
                else
                {
                    state.Rows.LastCeilingTopRowLights.AsSpan().CopyTo(state.Rows.RowLightsScratch);

                    if (tableIdx == state.Rows.ActiveFloorRowCount && state.Rows.LastFloorRowEndShade88 >= 0)
                        seg0StartShadeOverride88 = state.Rows.LastFloorRowEndShade88;
                }

                if (y > 0)
                {
                    if (nextIdx < state.Rows.ActiveFloorRowCount)
                    {
                        var nextSpan = state.Rows.FloorRowTable[nextIdx];
                        nextRowStartShade88 = lightEngine.ComputeRowStartLightDos(
                            state.Frame.Pose.CamX, state.Frame.Pose.CamZ, nextSpan.LeftU, nextSpan.LeftV);
                    }
                    else if (nextIdx == state.Rows.ActiveFloorRowCount && state.Rows.LastFloorRowEndShade88 >= 0)
                        nextRowStartShade88 = state.Rows.LastFloorRowEndShade88;
                    else nextRowStartShade88 = state.Rows.LastCeilingTopRowLights[0];
                }
            }
            else
            {
                lightEngine.ComputeRowLightsDos(
                    state.Frame.Pose.CamX,
                    state.Frame.Pose.CamZ,
                    span.LeftU,
                    span.LeftV,
                    span.RightU,
                    span.RightV,
                    state.Rows.RowLightsScratch);

                if (y == 0)
                    state.Rows.RowLightsScratch.AsSpan().CopyTo(state.Rows.LastCeilingTopRowLights);
                else if (nextIdx < ceilRowTable.Length)
                {
                    var nextSpan = ceilRowTable[nextIdx];
                    nextRowStartShade88 = lightEngine.ComputeRowStartLightDos(
                        state.Frame.Pose.CamX, state.Frame.Pose.CamZ, nextSpan.LeftU, nextSpan.LeftV);
                }
            }
        }

        rasterizer.DrawPlaneScanline(
            framebuffer,
            y,
            ceilTex,
            startU,
            startV,
            stepU,
            stepV,
            state.Rows.RowLightsScratch,
            state.Frame.World.LightTable,
            state.Frame.Light.IsFullDaylight,
            true,
            state.Frame.World.FogFillColor,
            nextRowStartShade88,
            seg0StartShadeOverride88,
            textures);
    }
}
