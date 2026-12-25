namespace ArenaRE;

/// <summary>Raycasts the 40x25 outdoor fog noise grid and applies 8x8 bilinear error-diffusion fog shading.</summary>
[Level]
public class LevelFogOverlayRenderer(
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelLightState state,
    LevelLightTableLoader tables)
{
    private const int GroundPlaneNeg = -((0x0BB8 + 0x003C) << 18);
    private const long SkyPlaneNeg = -((long)(0x0300 + 0x003C) << 18);
    private const int ColIntervals = 39;
    private const int PinnedCityStagedTexFromLightTableDelta = 0xFB00;

    private readonly byte[] lastFogGridQuantized =
        new byte[LevelLightConstants.FogGridColumns * LevelLightConstants.FogGridRows];
    private bool hasCapturedFogGrid;

    /// <summary>Gets the last captured 40x25 fog grid quantized to 4.4 shade-row precision (1/16th row).</summary>
    public ReadOnlySpan<byte> LastFogGridQuantized => hasCapturedFogGrid ? lastFogGridQuantized : [];

    /// <summary>Advances fog scroll coordinates and applies the scrolling fog pass when active.</summary>
    public bool ApplyFogOverlay(ClassicFramebuffer fb, int clipBottom)
    {
        if (!state.IsFogOverlayActive)
            return false;

        ref var fogFlags = ref state.FogFlags;
        fogFlags.FogScrollX = (ushort)(fogFlags.FogScrollX + 4);
        fogFlags.FogScrollY = (ushort)(fogFlags.FogScrollY + 4);
        var renderCarry = tables.RenderCarryover;
        renderCarry.FogScrollX = fogFlags.FogScrollX;
        renderCarry.FogScrollY = fogFlags.FogScrollY;
        return ApplyFogOverlayUnconditional(fb, fogFlags.FogScrollX, fogFlags.FogScrollY, clipBottom);
    }

    /// <summary>Applies the scrolling fog pass at explicit scroll coordinates.</summary>
    public bool ApplyFogOverlay(ClassicFramebuffer fb, int scrollX, int scrollY, int clipBottom)
    {
        ref var fogFlags = ref state.FogFlags;
        fogFlags.FogScrollX = (ushort)scrollX;
        fogFlags.FogScrollY = (ushort)scrollY;
        var renderCarry = tables.RenderCarryover;
        renderCarry.FogScrollX = fogFlags.FogScrollX;
        renderCarry.FogScrollY = fogFlags.FogScrollY;
        return ApplyFogOverlayUnconditional(fb, fogFlags.FogScrollX, fogFlags.FogScrollY, clipBottom);
    }

    /// <summary>Raycasts the 40x25 fog density grid from the 128x128 16-bit fog noise map.</summary>
    public bool BuildFogGridFromMap(int scrollX, int scrollY, int clipBottom)
    {
        tables.EnsureTablesInitialized();
        tables.EnsureFogNoiseLoaded();
        RotateFogCorners();
        var rowDenom = clipBottom >> 3;

        if (rowDenom <= 0)
            return false;

        const long skyScaled = SkyPlaneNeg * (1L << 31);
        var skyRatio = -(int)(skyScaled / GroundPlaneNeg);
        var camPos = motor.CameraPosition;
        var baseX = (int)(short)((ushort)camPos.X + (ushort)scrollX);
        var baseY = (int)(short)((ushort)camPos.Y + (ushort)scrollY);

        for (var rowIdx = 0; rowIdx < LevelLightConstants.FogGridRows; rowIdx++)
            FillFogGridRow(rowIdx, rowDenom, skyRatio, baseX, baseY);

        return true;
    }

    /// <summary>Applies the bilinear 8x8 cell fog shading pass with error-diffusion dithering over <paramref name="fb"/>.</summary>
    public bool ShadeFogScreenPass(ClassicFramebuffer fb, int clipBottom)
    {
        var initialStrips = (clipBottom + 7) >> 3;

        if (initialStrips <= 0)
            return false;

        ref var fog = ref state.Fog;
        fog.Grid.AsSpan(9 * LevelLightConstants.FogGridColumns, LevelLightConstants.FogGridColumns).Clear();

        for (var i = 0; i < lastFogGridQuantized.Length && i < fog.Grid.Length; i++)
            lastFogGridQuantized[i] = (byte)Math.Clamp(fog.Grid[i] >> 4, 0, 255);

        hasCapturedFogGrid = true;
        var pixels = fb.Pixels;
        var activeTable = tables.ActiveLightTable;
        var lut = activeTable.Entries;
        var maxLutRow = activeTable.RowCount - 1;
        var fbOff = 0;

        for (var strip = 0; strip < initialStrips && strip + 1 < LevelLightConstants.FogGridRows; strip++)
        {
            if (!ShadeFogStrip(strip, initialStrips, pixels, lut, maxLutRow, ref fbOff))
                return true;
        }

        return true;
    }

    private bool ApplyFogOverlayUnconditional(ClassicFramebuffer fb, int scrollX, int scrollY, int clipBottom)
    {
        var gridOk = BuildFogGridFromMap(scrollX, scrollY, clipBottom);
        var shadeOk = ShadeFogScreenPass(fb, clipBottom);

        if (gridOk && shadeOk)
            state.FogFlags.IsFogOverlayApplied = true;

        return gridOk && shadeOk;
    }

    private void RotateFogCorners()
    {
        var turnAngle = (0x01FF - motor.Heading) & 0x01FF;
        ref var fog = ref state.Fog;
        ref var tbl = ref state.Tables;

        for (var c = 0; c < 4; c++)
        {
            var baseOff = c * 3;
            var (rx, rz) = LevelLightMath.RotateXZ(
                tbl.SinTable, tbl.CosTable, turnAngle, fog.CornerBase[baseOff], fog.CornerBase[baseOff + 2]);
            fog.CornerRot[baseOff] = rx;
            fog.CornerRot[baseOff + 1] = fog.CornerBase[baseOff + 1];
            fog.CornerRot[baseOff + 2] = rz;
        }
    }

    private void FillFogGridRow(int rowIdx, int rowDenom, int skyRatio, int baseX, int baseY)
    {
        ref var fog = ref state.Fog;
        var rot = fog.CornerRot;
        var leftRx = LevelLightMath.InterpFogEdge((ushort)rot[0], (ushort)rot[6], rowIdx, rowDenom);
        var leftRy = LevelLightMath.InterpFogEdge((ushort)rot[1], (ushort)rot[7], rowIdx, rowDenom);
        var leftRz = LevelLightMath.InterpFogEdge((ushort)rot[2], (ushort)rot[8], rowIdx, rowDenom);
        var rightRx = LevelLightMath.InterpFogEdge((ushort)rot[3], (ushort)rot[9], rowIdx, rowDenom);
        var rightRy = LevelLightMath.InterpFogEdge((ushort)rot[4], (ushort)rot[10], rowIdx, rowDenom);
        var rightRz = LevelLightMath.InterpFogEdge((ushort)rot[5], (ushort)rot[11], rowIdx, rowDenom);
        var stepRx = (int)(((long)(short)(rightRx - leftRx) * 65536L) / ColIntervals);
        var stepRz = (int)(((long)(short)(rightRz - leftRz) * 65536L) / ColIntervals);
        var yScaledLeft = (short)leftRy * fog.RayYScale;
        var yScaledRight = (short)rightRy * fog.RayYScale;
        var yStep64 = (long)(yScaledRight - yScaledLeft) * fog.ColRecip;
        var yAccumHi = (uint)yScaledLeft;
        uint yAccumLo = 0;
        var rayX = (uint)leftRx << 16;
        var rayZ = (uint)leftRz << 16;
        var outIdx = rowIdx * LevelLightConstants.FogGridColumns;

        for (var col = 0; col < LevelLightConstants.FogGridColumns; col++)
        {
            fog.Grid[outIdx++] = SampleFogRay((int)yAccumHi, rayX, rayZ, skyRatio, baseX, baseY, fog.NoiseMap);
            var yNext = (((ulong)yAccumHi << 32) | yAccumLo) + (ulong)yStep64;
            yAccumLo = (uint)yNext;
            yAccumHi = (uint)(yNext >> 32);
            rayX += (uint)stepRx;
            rayZ += (uint)stepRz;
        }
    }

    private static ushort SampleFogRay(
        int denom, uint rayX, uint rayZ, int skyRatio, int baseX, int baseY, ushort[] noiseMap)
    {
        if (denom == 0)
            return (ushort)((GroundPlaneNeg & 0x00FF) | LevelLightConstants.FogHorizonFallbackShade);

        var rayT = GroundPlaneNeg / denom;

        if (rayT < 0)
        {
            var skyProd = (long)rayT * skyRatio;
            rayT = (int)(uint)((ulong)skyProd >> 31);
        }

        var hitDx = (int)(uint)((ulong)((long)rayT * (int)rayX) >> 24);
        var texU = (int)((uint)hitDx + (uint)baseX) >> 6;
        var hitDz = (int)(uint)((ulong)((long)rayT * (int)rayZ) >> 24);
        var texV = (int)((uint)hitDz + (uint)baseY) >> 6;
        return noiseMap[((texU & 0x7F) << 7) | (texV & 0x7F)];
    }

    private bool ShadeFogStrip(
        int strip, int initialStrips, Span<byte> pixels, ReadOnlySpan<byte> lut, int maxLutRow, ref int fbOff)
    {
        ref var fog = ref state.Fog;
        var prevRowBase = strip * LevelLightConstants.FogGridColumns;
        var nextRowBase = (strip + 1) * LevelLightConstants.FogGridColumns;

        for (var col = 0; col < LevelLightConstants.FogGridColumns; col++)
        {
            var diff = (short)(fog.Grid[nextRowBase + col] - fog.Grid[prevRowBase + col]);
            fog.VertDeltas[col] = (short)(diff >> 3);
        }

        var scanlineCount = initialStrips - strip == 1 ? 2 : 8;

        for (var line = 0; line < scanlineCount; line++)
        {
            if (fbOff + ClassicFramebuffer.Width > pixels.Length)
                return false;

            ShadeFogScanline(prevRowBase, nextRowBase, pixels, lut, maxLutRow, ref fbOff);
        }

        return true;
    }

    private void ShadeFogScanline(
        int prevRowBase, int nextRowBase, Span<byte> pixels, ReadOnlySpan<byte> lut, int maxLutRow, ref int fbOff)
    {
        ref var fog = ref state.Fog;
        byte ditherError = 0;

        for (var col = 0; col < LevelLightConstants.FogGridColumns; col++)
        {
            var cellIdx = prevRowBase + col;
            var shadeValue = fog.Grid[cellIdx];
            var rightShade = col + 1 < LevelLightConstants.FogGridColumns ? fog.Grid[cellIdx + 1] : fog.Grid[nextRowBase];
            var horizStep = (short)((short)(rightShade - shadeValue) >> 3);
            fog.Grid[cellIdx] = (ushort)(shadeValue + (ushort)fog.VertDeltas[col]);

            for (var px = 0; px < 8; px++)
            {
                var sum = (ushort)(ditherError + shadeValue);
                ditherError = (byte)(sum & 0xFF);
                var shadeRow = sum >> 8;
                pixels[fbOff] = shadeRow <= maxLutRow
                    ? lut[shadeRow * LightTable.Columns + pixels[fbOff]]
                    : ResolveOverflowFogPixel(shadeRow, pixels[fbOff]);
                fbOff++;
                shadeValue = (ushort)(shadeValue + (ushort)horizStep);
            }
        }
    }

    private byte ResolveOverflowFogPixel(int shadeRow, byte srcPixel)
    {
        var renderCarry = tables.RenderCarryover;

        if (grid.Meta.AreaKind == ArenaAreaKind.City)
        {
            if (!renderCarry.SpellPreviewPinnedBlock || renderCarry.SubscreenRelocatedPlanes)
                return 0;

            var stagedOff = (shadeRow << 8) + srcPixel - PinnedCityStagedTexFromLightTableDelta;
            var stagedTex = tables.GetLastStagedInfTextureTile();
            return (uint)stagedOff < (uint)stagedTex.Length ? stagedTex[stagedOff] : (byte)0;
        }

        if (renderCarry.SubscreenRelocatedPlanes
            || grid.FloorPlane.Length != LevelSpriteTranslucentBlit.FullFloorPlaneWords)
        {
            return 0;
        }

        var off = (shadeRow << 8) + srcPixel - LevelSpriteTranslucentBlit.FloorFromLightTableDelta;

        if ((uint)off < LevelSpriteTranslucentBlit.FullFloorPlaneWords * 2u)
        {
            var word = (ushort)(grid.FloorPlane[off >> 1] + LevelSpriteTranslucentBlit.FloorPlaneSegmentBias);
            return (byte)((off & 1) != 0 ? (word >> 8) : (word & 0xFF));
        }

        return 0;
    }
}
