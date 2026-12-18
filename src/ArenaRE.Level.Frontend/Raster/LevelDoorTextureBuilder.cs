namespace ArenaRE;

/// <summary>Pure texture transposition, sliding/raising/splitting door shift, and temporary wall dissolve helpers.</summary>
public static class LevelDoorTextureBuilder
{
    /// <summary>Transposes a 64x64 row-major texture into column-major layout for vertical wall-column rendering.</summary>
    public static void TransposeTexture64x64(ReadOnlySpan<byte> rowMajorSrc, Span<byte> colMajorDst)
    {
        if (rowMajorSrc.Length < LevelRasterConstants.TexturePixelCount)
            throw new ArgumentException("Source texture must contain at least 4096 bytes.", nameof(rowMajorSrc));

        if (colMajorDst.Length < LevelRasterConstants.TexturePixelCount)
            throw new ArgumentException("Destination texture must contain at least 4096 bytes.", nameof(colMajorDst));

        for (var col = 0; col < LevelRasterConstants.TextureDim; col++)
        {
            var dstBase = col * LevelRasterConstants.TextureDim;

            for (var row = 0; row < LevelRasterConstants.TextureDim; row++)
                colMajorDst[dstBase + row] = rowMajorSrc[row * LevelRasterConstants.TextureDim + col];
        }
    }

    /// <summary>Builds a shifted column-major 64x64 door texture for sliding, raising, or center-splitting doors.</summary>
    public static void BuildDoorTexture(
        ReadOnlySpan<byte> colMajorSrc,
        Span<byte> colMajorDst,
        int doorStyle,
        int openStep)
    {
        if (colMajorSrc.Length < LevelRasterConstants.TexturePixelCount
            || colMajorDst.Length < LevelRasterConstants.TexturePixelCount)
            throw new ArgumentException("Door textures must contain at least 4096 bytes.");

        var clampedStep = Math.Clamp(openStep, 0, 8);

        if (clampedStep == 0 || doorStyle == LevelRasterConstants.DoorStyleSwinging)
        {
            colMajorSrc[..LevelRasterConstants.TexturePixelCount].CopyTo(colMajorDst);
            return;
        }

        colMajorDst[..LevelRasterConstants.TexturePixelCount].Clear();

        if (doorStyle == LevelRasterConstants.DoorStyleSliding)
        {
            BuildSlidingDoor(colMajorSrc, colMajorDst, clampedStep);
            return;
        }

        if (doorStyle == LevelRasterConstants.DoorStyleRaising)
        {
            BuildRaisingDoor(colMajorSrc, colMajorDst, clampedStep);
            return;
        }

        if (doorStyle == LevelRasterConstants.DoorStyleSplitting)
            BuildSplittingDoor(colMajorSrc, colMajorDst, clampedStep);
    }

    /// <summary>Returns whether pixel <c>(screenX, screenY)</c> is visible during a 16-frame temporary wall dissolve.</summary>
    public static bool TestPasswallDissolvePixel(int screenX, int screenY, int dissolveFrame)
    {
        if (dissolveFrame < 0 || dissolveFrame >= LevelRasterConstants.DissolveFrameCount)
            return true;

        var cell = ((screenY & 3) << 2) | (screenX & 3);
        return LevelRasterConstants.Bayer4x4Thresholds[cell] <= dissolveFrame;
    }

    /// <summary>Computes the temporary-wall shading override row (0..13) for Passwall or Create Wall fade frames.</summary>
    public static int ComputeTempWallShadeRow(int remainingTicks, bool isCreateWall)
    {
        var clamped = Math.Clamp(remainingTicks, 0, LevelRasterConstants.WallMaxShadeRow);
        return isCreateWall ? clamped : LevelRasterConstants.WallMaxShadeRow - clamped;
    }

    private static void BuildSlidingDoor(ReadOnlySpan<byte> colMajorSrc, Span<byte> colMajorDst, int clampedStep)
    {
        var shiftCols = Math.Min(LevelRasterConstants.TextureDim, clampedStep * 8);
        var remainCols = LevelRasterConstants.TextureDim - shiftCols;

        if (remainCols > 0)
            colMajorSrc.Slice(shiftCols * LevelRasterConstants.TextureDim, remainCols * LevelRasterConstants.TextureDim)
                .CopyTo(colMajorDst);
    }

    private static void BuildRaisingDoor(ReadOnlySpan<byte> colMajorSrc, Span<byte> colMajorDst, int clampedStep)
    {
        var shiftRows = Math.Min(LevelRasterConstants.TextureDim, clampedStep * 8);
        var remainRows = LevelRasterConstants.TextureDim - shiftRows;

        if (remainRows <= 0)
            return;

        for (var col = 0; col < LevelRasterConstants.TextureDim; col++)
        {
            var colOff = col * LevelRasterConstants.TextureDim;
            colMajorSrc.Slice(colOff + shiftRows, remainRows).CopyTo(colMajorDst.Slice(colOff, remainRows));
        }
    }

    private static void BuildSplittingDoor(ReadOnlySpan<byte> colMajorSrc, Span<byte> colMajorDst, int clampedStep)
    {
        const int halfDim = LevelRasterConstants.TextureDim / 2;
        var shiftCols = Math.Min(halfDim, clampedStep * 4);
        var halfRemain = halfDim - shiftCols;

        if (halfRemain <= 0)
            return;

        colMajorSrc.Slice(shiftCols * LevelRasterConstants.TextureDim, halfRemain * LevelRasterConstants.TextureDim)
            .CopyTo(colMajorDst);
        var rightSrcStart = halfDim * LevelRasterConstants.TextureDim;
        var rightDstStart = (halfDim + shiftCols) * LevelRasterConstants.TextureDim;
        colMajorSrc.Slice(rightSrcStart, halfRemain * LevelRasterConstants.TextureDim)
            .CopyTo(colMajorDst.Slice(rightDstStart, halfRemain * LevelRasterConstants.TextureDim));
    }
}
