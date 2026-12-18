namespace ArenaRE;

/// <summary>16.16 fixed-point perimeter edge walking for 2D convex polygon rasterization.</summary>
public static class LevelPolyEdgeWalker
{
    /// <summary>Finds the index and Y coordinate of the topmost screen vertex.</summary>
    public static int FindTopVertexIndex(ReadOnlySpan<ProjectedPolyVertex> vertices, out short minY)
    {
        minY = LevelRasterConstants.PolyInitialMinY;
        var topIdx = 0;

        for (var i = 0; i < vertices.Length; i++)
        {
            if (vertices[i].ScreenY < minY)
            {
                minY = vertices[i].ScreenY;
                topIdx = i;
            }
        }

        return topIdx;
    }

    /// <summary>Advances the forward-walked polygon perimeter edge tracking span end coordinates.</summary>
    public static bool WalkForwardEdge(ReadOnlySpan<ProjectedPolyVertex> vertices, ref PolyEdgeState edgeState)
    {
        var count = vertices.Length;
        var nextIdx = edgeState.Left.VertIdx;
        int startIdx;
        short targetY;

        while (true)
        {
            startIdx = nextIdx;
            nextIdx++;

            if (nextIdx == count)
                nextIdx = 0;

            edgeState.VertsRemaining--;

            if (edgeState.VertsRemaining <= 0)
                return true;

            targetY = vertices[nextIdx].ScreenY;

            if (targetY > edgeState.CurY)
                break;
        }

        return InitEdgeSide(vertices[startIdx], vertices[nextIdx], nextIdx, targetY, edgeState.CurY, ref edgeState.Left);
    }

    /// <summary>Advances the backward-walked polygon perimeter edge tracking span start coordinates.</summary>
    public static bool WalkBackwardEdge(ReadOnlySpan<ProjectedPolyVertex> vertices, ref PolyEdgeState edgeState)
    {
        var count = vertices.Length;
        var nextIdx = edgeState.Right.VertIdx;
        int startIdx;
        short targetY;

        while (true)
        {
            startIdx = nextIdx;

            if (nextIdx == 0)
                nextIdx = count;

            nextIdx--;
            edgeState.VertsRemaining--;

            if (edgeState.VertsRemaining <= 0)
                return true;

            targetY = vertices[nextIdx].ScreenY;

            if (targetY > edgeState.CurY)
                break;
        }

        return InitEdgeSide(vertices[startIdx], vertices[nextIdx], nextIdx, targetY, edgeState.CurY, ref edgeState.Right);
    }

    /// <summary>Advances one active polygon edge side by a single scanline.</summary>
    public static void StepEdgeSide(ref PolyEdgeSide side)
    {
        side.UFixed += side.StepU;
        side.VFixed += side.StepV;
        side.XFixed += side.StepX;
    }

    private static bool InitEdgeSide(
        ProjectedPolyVertex sv,
        ProjectedPolyVertex nv,
        int nextIdx,
        short targetY,
        int curY,
        ref PolyEdgeSide side)
    {
        side.EndY = targetY;
        var negDy = -(targetY - curY);

        if (!LevelRasterMath.TryEdgeSlopeFixed16((ushort)sv.ScreenX, (ushort)nv.ScreenX, negDy, out side.StepX)
            || !LevelRasterMath.TryEdgeSlopeFixed16((ushort)sv.U, (ushort)nv.U, negDy, out side.StepU)
            || !LevelRasterMath.TryEdgeSlopeFixed16((ushort)sv.V, (ushort)nv.V, negDy, out side.StepV))
            return false;

        side.XFixed = (uint)(ushort)sv.ScreenX << 16;
        side.UFixed = (uint)(ushort)sv.U << 16;
        side.VFixed = (uint)(ushort)sv.V << 16;
        side.VertIdx = nextIdx;
        return true;
    }
}
