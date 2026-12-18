namespace ArenaRE;

/// <summary>Pure backface culling, near-plane wall clipping, vertex projection, and diagonal shake presentation helpers.</summary>
public static class LevelRenderMath
{
    /// <summary>Returns whether a cardinal vertical wall face is facing away from the camera.</summary>
    public static bool IsFaceBackfaceCulled(int wx0, int wz0, int wx1, int wz1, int faceSide, int camX, int camZ)
    {
        var midX = (ushort)((ushort)wx0 + (ushort)wx1) >> 1;
        var midZ = (ushort)((ushort)wz0 + (ushort)wz1) >> 1;
        var xCode = (short)(midX - (ushort)camX) >= 0 ? (byte)0x40 : (byte)0xC0;
        var zCode = (short)(midZ - (ushort)camZ) >= 0 ? (byte)0x80 : (byte)0x00;
        var sideCode = (byte)((faceSide & 0x03) << 6);
        return xCode == sideCode || zCode == sideCode;
    }

    /// <summary>Clips a vertical wall edge against the near plane and computes clipped horizontal texture offset and span.</summary>
    public static bool ClipWallEdgeToNearPlane(
        ref short camX0,
        ref short camZ0,
        ref short camX1,
        ref short camZ1,
        out int texUStart,
        out int texUSpan)
    {
        texUStart = 0;
        texUSpan = LevelRasterConstants.TexturePixelCount;

        if (camZ0 >= LevelRenderConstants.NearPlaneClipZ && camZ1 >= LevelRenderConstants.NearPlaneClipZ)
            return true;

        var origSpan = ComputeEdgeMajorSpan(camX0, camZ0, camX1, camZ1);

        if (origSpan == 0)
            return false;

        if (camZ1 > LevelRenderConstants.NearPlaneClipZ)
        {
            if (!LevelRasterMath.IntersectEdgeNearPlane(camX1, camZ1, camX0, camZ0, LevelRenderConstants.NearPlaneClipZ, out var crossed))
                return false;

            camX0 = ClampClippedNearX(crossed);
            camZ0 = LevelRenderConstants.NearPlaneClipZ;
            var afterSpan = ComputeEdgeMajorSpan(camX0, camZ0, camX1, camZ1);
            var cols = (int)(((uint)afterSpan << 6) / origSpan);
            texUSpan = (cols << 6) & 0xFFFF;
            texUStart = (LevelRasterConstants.TexturePixelCount - texUSpan) & 0xFFFF;
            return true;
        }

        if (camZ0 <= LevelRenderConstants.NearPlaneClipZ)
            return false;

        if (!LevelRasterMath.IntersectEdgeNearPlane(camX0, camZ0, camX1, camZ1, LevelRenderConstants.NearPlaneClipZ, out var crossed1))
            return false;

        camX1 = ClampClippedNearX(crossed1);
        camZ1 = LevelRenderConstants.NearPlaneClipZ;
        var afterSpan1 = ComputeEdgeMajorSpan(camX0, camZ0, camX1, camZ1);
        var cols1 = (int)(((uint)afterSpan1 << 6) / origSpan);
        texUSpan = (cols1 << 6) & 0xFFFF;
        return true;
    }

    /// <summary>Projects a vertical wall endpoint into 2D screen coordinates with classic horizontal range clamping.</summary>
    public static bool ProjectFaceVertex(
        short eyeX,
        short eyeY,
        short rawZ,
        int horizonY,
        out short screenX,
        out short screenY)
    {
        screenX = 0;
        screenY = 0;

        if (rawZ <= 0)
            return false;

        var clampedX = eyeX;

        if (clampedX >= 0)
        {
            if (clampedX >= LevelRenderConstants.VertexMaxPosX)
                return false;

            if (rawZ == LevelRenderConstants.VertexNearClampX && clampedX <= LevelRenderConstants.VertexNearClampX)
                clampedX = LevelRenderConstants.VertexNearClampX;
        }
        else
        {
            if (clampedX < LevelRenderConstants.VertexMinNegX)
                return false;

            if (rawZ == LevelRenderConstants.VertexNearClampX && clampedX >= -LevelRenderConstants.VertexNearClampX)
                clampedX = -LevelRenderConstants.VertexNearClampX;
        }

        var qx = (clampedX * LevelRenderConstants.ProjScaleX) / rawZ;
        var qy = (eyeY * LevelRenderConstants.ProjScaleY) / rawZ;

        if (qx < short.MinValue || qx > short.MaxValue || qy < short.MinValue || qy > short.MaxValue)
            return false;

        screenX = (short)(qx + LevelRenderConstants.ViewCenterX);
        screenY = (short)(qy + horizonY);
        return true;
    }

    /// <summary>Projects a vertical world coordinate at depth <paramref name="rawZ"/> into screen Y.</summary>
    public static bool TryProjectY(short eyeY, short rawZ, int horizonY, out short screenY)
    {
        screenY = 0;

        if (rawZ <= 0)
            return false;

        var qy = (eyeY * LevelRenderConstants.ProjScaleY) / rawZ;

        if (qy < short.MinValue || qy > short.MaxValue)
            return false;

        screenY = (short)(qy + horizonY);
        return true;
    }

    /// <summary>Returns whether a neighbor wall word is an opaque solid wall or matching diagonal hiding a shared side.</summary>
    public static bool IsNeighborOccluding(ushort nbWord) =>
        (nbWord & 0xFF) == (nbWord >> 8) && ((short)nbWord > 0 || (nbWord >> 12) == 0xD);

    /// <summary>Unpacks the 2-bit upper wall tier index from a ceiling-plane tile word.</summary>
    public static int UnpackUpperWallTier(ushort tileWord) => ((tileWord >> 7) & 1) | (((tileWord >> 15) & 1) << 1);

    /// <summary>Computes a deterministic 15-bit townsfolk clothing color band mask from entity identity.</summary>
    public static ushort ComputeTownsfolkColorMask(EntMutIdx ent)
    {
        if (ent.HasPaletteSeed && ent.PaletteSeed != 0)
            return (ushort)(ent.PaletteSeed & 0x7FFF);

        var hash = (uint)(ent.CreatureTypeId * 2654435761u)
            ^ (uint)(ent.MaxHp * 40503u)
            ^ (uint)(ent.FlatIndex * 12289u)
            ^ (uint)(ent.GoldAmount * 7919u);
        return (ushort)((hash ^ (hash >> 15)) & 0x7FFF);
    }

    /// <summary>Blits the 320x147 draw page to <paramref name="target"/> with slanted diagonal strip shake distortion.</summary>
    public static void PresentViewWithShake(ClassicFramebuffer drawPage, ClassicFramebuffer target, int shake)
    {
        var src = drawPage.Pixels;
        var dst = target.Pixels;
        const int viewBytes = LevelRenderConstants.ViewportHeight * LevelRenderConstants.ViewportWidth;

        if (shake == 0)
        {
            src.Slice(0, viewBytes).CopyTo(dst.Slice(0, viewBytes));
            return;
        }

        var shake16 = (ushort)(short)shake;
        var negativeShake = (short)shake16 < 0;
        var absShake = negativeShake ? (ushort)(0u - shake16) : shake16;
        var shift = (byte)(absShake & 0x1Fu);
        var powVal = shift < 16 ? (ushort)(1u << shift) : (ushort)0;
        var halfVal = (ushort)(powVal >> 1);
        var halfOffset = negativeShake ? (ushort)(0u - halfVal) : halfVal;
        var colDelta = negativeShake ? (ushort)0xFFFF : (ushort)1;
        var rowDelta = negativeShake ? (ushort)LevelRenderConstants.ViewportWidth : LevelRenderConstants.NegViewportWidth;
        var bandRows = shift < 16 ? (ushort)(LevelRenderConstants.ViewportHeight >> shift) : (ushort)0;
        var bandDwords = (ushort)((shift < 16 ? (ushort)(LevelRenderConstants.ViewportWidth >> shift) : (ushort)0) >> 2);
        var stripCount = (byte)(powVal & 0xFFu);

        if (bandRows == 0 || stripCount == 0)
            return;

        BlitShakePasses(src, dst, halfOffset, colDelta, rowDelta, bandRows, bandDwords, stripCount);
    }

    private static void BlitShakePasses(
        ReadOnlySpan<byte> src,
        Span<byte> dst,
        ushort halfOffset,
        ushort colDelta,
        ushort rowDelta,
        ushort bandRows,
        ushort bandDwords,
        byte stripCount)
    {
        const ushort limitOff = LevelRenderConstants.ViewportHeight * LevelRenderConstants.ViewportWidth;
        ushort srcOff = 0;
        var dstOff = ComputeInitialShakeDstOffset(srcOff, halfOffset);
        var skipBytes = (ushort)(bandDwords << 2);

        for (var pass = 0; pass < stripCount; pass++)
        {
            for (var row = 0; row < bandRows; row++)
            {
                BlitShakeRowStrips(src, dst, limitOff, rowDelta, bandDwords, skipBytes, stripCount, dstOff, srcOff);
                dstOff = (ushort)(dstOff + LevelRenderConstants.ViewportWidth);
                srcOff = (ushort)(srcOff + LevelRenderConstants.ViewportWidth);
            }

            dstOff = (ushort)(dstOff + colDelta);
        }
    }

    private static void BlitShakeRowStrips(
        ReadOnlySpan<byte> src,
        Span<byte> dst,
        ushort limitOff,
        ushort rowDelta,
        ushort bandDwords,
        ushort skipBytes,
        byte stripCount,
        ushort dstOff,
        ushort srcOff)
    {
        for (var strip = 0; strip < stripCount; strip++)
        {
            if (dstOff < limitOff)
            {
                for (var dw = 0; dw < bandDwords; dw++)
                {
                    for (var b = 0; b < 4; b++)
                    {
                        var d = (ushort)(dstOff + b);
                        var s = (ushort)(srcOff + b);

                        if (d < ClassicFramebuffer.PixelCount && s < ClassicFramebuffer.PixelCount)
                            dst[d] = src[s];
                    }

                    dstOff = (ushort)(dstOff + 4);
                    srcOff = (ushort)(srcOff + 4);
                }

                dstOff = (ushort)(dstOff + rowDelta);

                if (dstOff >= limitOff)
                    break;
            }
            else
            {
                dstOff = (ushort)(dstOff + skipBytes);
                srcOff = (ushort)(srcOff + skipBytes);
                dstOff = (ushort)(dstOff + rowDelta);
            }
        }
    }

    private static ushort ComputeInitialShakeDstOffset(ushort srcOff, ushort halfOffset)
    {
        var dstOff = (ushort)(srcOff - halfOffset);
        var doubledHalf = (ushort)(halfOffset + halfOffset);

        if ((short)doubledHalf < 0)
        {
            var negRow = (ushort)((ushort)(0u - doubledHalf) >> 1);
            return (ushort)(dstOff - (ushort)(negRow * LevelRenderConstants.ViewportWidth));
        }

        var posRow = (ushort)(doubledHalf >> 1);
        return (ushort)(dstOff + (ushort)(posRow * LevelRenderConstants.ViewportWidth));
    }

    private static ushort ComputeEdgeMajorSpan(short x0, short z0, short x1, short z1)
    {
        var dx = (ushort)Math.Abs(x0 - x1);
        var dz = (ushort)Math.Abs(z0 - z1);
        return dx >= dz ? dx : dz;
    }

    private static short ClampClippedNearX(short eyeX)
    {
        if (eyeX < 0)
            return eyeX < -LevelRenderConstants.NearClipMinAbsX ? eyeX : (short)-LevelRenderConstants.NearClipMinAbsX;

        return eyeX > LevelRenderConstants.NearClipMinAbsX ? eyeX : LevelRenderConstants.NearClipMinAbsX;
    }
}
