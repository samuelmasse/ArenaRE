namespace ArenaRE;

/// <summary>Pure fixed-point frustum clipping, near-plane intersection, and billboard projection helpers.</summary>
public static class LevelRasterMath
{
    /// <summary>Computes the 5-bit 3D view-frustum outcode against <c>|x| &lt;= z</c> and <c>|y| &lt;= z</c>.</summary>
    public static byte ComputeViewOutcode(short coordX, short coordY, short coordZ)
    {
        var negZ = (short)(0 - (ushort)coordZ);

        if (coordZ > 0)
        {
            byte code = 0;

            if (coordX < negZ)
                code |= LevelRasterConstants.OutcodeLeft;
            else if (coordX > coordZ)
                code |= LevelRasterConstants.OutcodeRight;

            if (coordY > coordZ)
                code |= LevelRasterConstants.OutcodeTop;
            else if (coordY < negZ)
                code |= LevelRasterConstants.OutcodeBottom;

            return code;
        }

        var behindCode = LevelRasterConstants.OutcodeBehind;

        if (coordX >= negZ)
            behindCode |= LevelRasterConstants.OutcodeRight;
        else if (coordX <= coordZ)
            behindCode |= LevelRasterConstants.OutcodeLeft;
        else behindCode |= LevelRasterConstants.OutcodeLeft | LevelRasterConstants.OutcodeRight;

        if (coordY <= coordZ)
            behindCode |= LevelRasterConstants.OutcodeBottom;
        else if (coordY >= negZ)
            behindCode |= LevelRasterConstants.OutcodeTop;
        else behindCode |= LevelRasterConstants.OutcodeTop | LevelRasterConstants.OutcodeBottom;

        return behindCode;
    }

    /// <summary>Intersects a 2D camera-space edge with horizontal depth plane <paramref name="planeZ"/>.</summary>
    public static bool IntersectEdgeNearPlane(short x0, short z0, short x1, short z1, short planeZ, out short clippedX)
    {
        var spanX = (short)((ushort)x1 - (ushort)x0);
        var planeDelta = (short)((ushort)planeZ - (ushort)z0);
        var spanZ = (short)((ushort)z1 - (ushort)z0);

        if (!TrySignedDiv16(spanX * planeDelta, spanZ, out var offsetX))
        {
            clippedX = 0;
            return false;
        }

        clippedX = (short)((ushort)offsetX + (ushort)x0);
        return true;
    }

    /// <summary>Clips a homogeneous polygon against one frustum plane using Q15 edge intersection and UV interpolation.</summary>
    public static bool ClipPolygonAgainstPlane(
        ReadOnlySpan<ClipVertex3D> src,
        Span<ClipVertex3D> dst,
        byte planeMask,
        out int outCount,
        out byte orOutcodes,
        out byte andOutcodes,
        bool saturateOnOverflow)
    {
        orOutcodes = 0x00;
        andOutcodes = 0xFF;
        outCount = 0;
        var srcCount = src.Length;

        if (srcCount < 2)
            return true;

        for (var idx = 0; idx < srcCount; idx++)
        {
            var curIndex = (idx + 1) % srcCount;
            var cur = src[curIndex];

            if ((cur.Outcode & planeMask) == 0)
            {
                if (!EmitClipVertex(dst, ref outCount, cur, ref orOutcodes, ref andOutcodes))
                    return false;
            }
            else if (!ClipOutsideVertex(
                         src, idx, curIndex, cur, dst, planeMask, saturateOnOverflow, ref outCount, ref orOutcodes, ref andOutcodes))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Performs signed 32-by-16 division, returning false on zero divisor or 16-bit quotient overflow.</summary>
    public static bool TrySignedDiv16(int dividend, short divisor, out short quotient)
    {
        if (divisor == 0)
        {
            quotient = 0;
            return false;
        }

        var q = dividend / divisor;

        if (q < short.MinValue || q > short.MaxValue)
        {
            quotient = 0;
            return false;
        }

        quotient = (short)q;
        return true;
    }

    /// <summary>Computes a 16.16 fixed-point edge step from two unsigned 16-bit endpoint values.</summary>
    public static bool TryEdgeSlopeFixed16(ushort startVal, ushort endVal, int negDy, out uint slope)
    {
        var diff16 = (ushort)(startVal - endVal);
        var dividend = (int)((uint)diff16 << 16);

        if (negDy == 0 || (dividend == int.MinValue && negDy == -1))
        {
            slope = 0;
            return false;
        }

        slope = (uint)(dividend / negDy);
        return true;
    }

    /// <summary>Computes the arithmetic midpoint of two eye-space polygon vertices.</summary>
    public static PolyVertex3D Midpoint(PolyVertex3D a, PolyVertex3D b) =>
        new(
            (short)((a.X + b.X) >> 1),
            (short)((a.Y + b.Y) >> 1),
            (short)((a.Z + b.Z) >> 1),
            (short)((a.U + b.U) >> 1),
            (short)((a.V + b.V) >> 1));

    private static bool EmitClipVertex(
        Span<ClipVertex3D> dst,
        ref int outCount,
        in ClipVertex3D vertex,
        ref byte orOutcodes,
        ref byte andOutcodes)
    {
        if (outCount >= dst.Length)
            return false;

        dst[outCount++] = vertex;
        orOutcodes |= vertex.Outcode;
        andOutcodes &= vertex.Outcode;
        return true;
    }

    private static bool ClipOutsideVertex(
        ReadOnlySpan<ClipVertex3D> src,
        int prevIdx,
        int curIdx,
        in ClipVertex3D cur,
        Span<ClipVertex3D> dst,
        byte planeMask,
        bool saturateOnOverflow,
        ref int outCount,
        ref byte orOutcodes,
        ref byte andOutcodes)
    {
        var prev = src[prevIdx];

        if ((prev.Outcode & planeMask) == 0)
        {
            if (!IntersectEdgeAgainstPlane(cur, prev, planeMask, saturateOnOverflow, out var clippedPrev)
                || !EmitClipVertex(dst, ref outCount, clippedPrev, ref orOutcodes, ref andOutcodes))
                return false;
        }

        var next = src[(curIdx + 1) % src.Length];

        if ((next.Outcode & planeMask) == 0)
        {
            if (!IntersectEdgeAgainstPlane(cur, next, planeMask, saturateOnOverflow, out var clippedNext)
                || !EmitClipVertex(dst, ref outCount, clippedNext, ref orOutcodes, ref andOutcodes))
                return false;
        }

        return true;
    }

    private static bool IntersectEdgeAgainstPlane(
        in ClipVertex3D outer,
        in ClipVertex3D inner,
        byte planeMask,
        bool saturateOnOverflow,
        out ClipVertex3D result)
    {
        short numer;
        short denom;

        if (planeMask == LevelRasterConstants.OutcodeTop)
        {
            denom = (short)((ushort)outer.Y - (ushort)inner.Y - (ushort)outer.Z + (ushort)inner.Z);
            numer = (short)((ushort)inner.Z - (ushort)inner.Y);
        }
        else if (planeMask == LevelRasterConstants.OutcodeBottom)
        {
            denom = (short)((ushort)inner.Y + (ushort)inner.Z - (ushort)outer.Z - (ushort)outer.Y);
            numer = (short)((ushort)inner.Z + (ushort)inner.Y);
        }
        else if (planeMask == LevelRasterConstants.OutcodeRight)
        {
            denom = (short)((ushort)outer.Z - (ushort)outer.X + (ushort)inner.X - (ushort)inner.Z);
            numer = (short)((ushort)inner.X - (ushort)inner.Z);
        }
        else
        {
            denom = (short)((ushort)inner.X + (ushort)inner.Z - (ushort)outer.Z - (ushort)outer.X);
            numer = (short)((ushort)inner.Z + (ushort)inner.X);
        }

        if (!TryFixed15Div(numer, denom, saturateOnOverflow, out var factor))
        {
            result = default;
            return false;
        }

        var clippedX = LerpFixed15(inner.X, outer.X, factor);
        var clippedY = LerpFixed15(inner.Y, outer.Y, factor);
        var clippedZ = planeMask switch
        {
            LevelRasterConstants.OutcodeTop => clippedY,
            LevelRasterConstants.OutcodeBottom => (short)(0 - (ushort)clippedY),
            LevelRasterConstants.OutcodeRight => clippedX,
            _ => (short)(0 - (ushort)clippedX),
        };
        var clippedU = LerpFixed15(inner.U, outer.U, factor);
        var clippedV = outer.V == inner.V ? inner.V : LerpFixed15(inner.V, outer.V, factor);
        var outcode = ComputeViewOutcode(clippedX, clippedY, clippedZ);
        result = new(clippedX, clippedY, clippedZ, outcode, clippedU, clippedV);
        return true;
    }

    private static bool TryFixed15Div(short numerator, short denominator, bool saturateOnOverflow, out short quotient)
    {
        if (TrySignedDiv16(numerator * 32768, denominator, out quotient))
            return true;

        if (!saturateOnOverflow)
            return false;

        var shiftedHigh = (short)(numerator >> 1);
        quotient = (short)(shiftedHigh ^ denominator) < 0 ? (short)-32767 : (short)32767;
        return true;
    }

    private static short LerpFixed15(short baseVal, short targetVal, short factor)
    {
        var diff = (short)((ushort)targetVal - (ushort)baseVal);
        var prod = diff * factor;
        var scaled = (ushort)(((uint)prod << 1) >> 16);
        return (short)((ushort)baseVal + scaled);
    }
}
