namespace ArenaRE;

/// <summary>Pure geometry helpers for Arena cardinal wall corners, swinging/sliding/raising/splitting doors, and normals.</summary>
public static class LevelVulkanWorldGeometry
{
    private const float HeadingToRadians = (float)(2.0 * Math.PI / 512.0);

    /// <summary>Returns the outward horizontal unit normal for Arena cardinal face side (0=N, 1=E, 2=S, 3=W).</summary>
    public static Vec2 GetCardinalNormal(int sideDir) => sideDir switch
    {
        0 => new(0f, -1f),
        1 => new(1f, 0f),
        2 => new(0f, 1f),
        _ => new(-1f, 0f),
    };

    /// <summary>Returns whether a cardinal wall face is facing away from the camera, matching Classic integer rules when enabled.</summary>
    public static bool IsCardinalFaceCulled(
        in WorldBuildContext ctx, float x0, float z0, float x1, float z1, int side, Vec2 normal) =>
        ctx.Camera.UseClassicFaceCull
            ? LevelRenderMath.IsFaceBackfaceCulled(
                (int)x0, (int)z0, (int)x1, (int)z1, side, (int)ctx.Camera.CamX, (int)ctx.Camera.CamZ)
            : (ctx.Camera.CamX - x0) * normal.X + (ctx.Camera.CamZ - z0) * normal.Y <= 0f;

    /// <summary>Resolves world endpoints for a wall, edge-barrier, or diagonal face via <paramref name="wallCornerTable"/>.</summary>
    public static bool TryResolveWallSegment(
        ReadOnlySpan<short> wallCornerTable,
        int col,
        int row,
        int cornerBankOffset,
        int tableSide,
        int originalSide,
        out float x0,
        out float z0,
        out float x1,
        out float z1)
    {
        x0 = 0f;
        z0 = 0f;
        x1 = 0f;
        z1 = 0f;
        var idx = (cornerBankOffset + tableSide) * 4;

        if ((uint)(idx + 3) >= (uint)wallCornerTable.Length)
            return false;

        var baseX = col << 7;
        var baseZ = row << 7;
        var wx0 = baseX + wallCornerTable[idx];
        var wx1 = baseX + wallCornerTable[idx + 1];
        var wz0 = baseZ + wallCornerTable[idx + 2];
        var wz1 = baseZ + wallCornerTable[idx + 3];

        if (originalSide == 1)
            (wz0, wz1) = (wz1, wz0);
        else if (originalSide != 0 && originalSide != 3)
            (wx0, wx1) = (wx1, wx0);

        x0 = wx0;
        z0 = wz0;
        x1 = wx1;
        z1 = wz1;
        return true;
    }

    /// <summary>Emits one animated Arena door (swinging, sliding, raising, or center-splitting) into <paramref name="dst"/>.</summary>
    public static void EmitAnimatedDoor(
        GpuWorldVertexBuffer dst,
        float x0,
        float z0,
        float x1,
        float z1,
        float ceilH,
        int doorStyle,
        float progress,
        Vec2 normalXZ,
        uint texId)
    {
        var p = Math.Clamp(progress, 0f, 8f);

        if (p >= 7.95f && doorStyle != LevelRasterConstants.DoorStyleSwinging)
            return;

        const uint flags = GpuWorldVertex.FlagTransparentZero;

        if (doorStyle == LevelRasterConstants.DoorStyleSwinging)
        {
            EmitSwingingDoor(dst, x0, z0, x1, z1, ceilH, p, normalXZ, texId, flags);
            return;
        }

        var frac = p / 8f;

        if (doorStyle == LevelRasterConstants.DoorStyleSliding)
        {
            var keep = 1f - frac;
            var sx1 = x0 + (x1 - x0) * keep;
            var sz1 = z0 + (z1 - z0) * keep;
            dst.AddVerticalQuad(x0, z0, sx1, sz1, 0f, ceilH, frac * 64f, 64f, 0f, 64f, normalXZ, texId, flags);
            return;
        }

        if (doorStyle == LevelRasterConstants.DoorStyleRaising)
        {
            var botUp = ceilH * frac;
            dst.AddVerticalQuad(x0, z0, x1, z1, botUp, ceilH, 0f, 64f, frac * 64f, 64f, normalXZ, texId, flags);
            return;
        }

        var halfShift = frac * 0.5f;
        var leftEnd = 0.5f - halfShift;
        var rightStart = 0.5f + halfShift;
        var lx1 = x0 + (x1 - x0) * leftEnd;
        var lz1 = z0 + (z1 - z0) * leftEnd;
        var rx0 = x0 + (x1 - x0) * rightStart;
        var rz0 = z0 + (z1 - z0) * rightStart;
        dst.AddVerticalQuad(x0, z0, lx1, lz1, 0f, ceilH, frac * 32f, 32f, 0f, 64f, normalXZ, texId, flags);
        dst.AddVerticalQuad(rx0, rz0, x1, z1, 0f, ceilH, 32f, 64f - frac * 32f, 0f, 64f, normalXZ, texId, flags);
    }

    private static void EmitSwingingDoor(
        GpuWorldVertexBuffer dst,
        float x0,
        float z0,
        float x1,
        float z1,
        float ceilH,
        float progress,
        Vec2 normalXZ,
        uint texId,
        uint flags)
    {
        var ex = x1;
        var ez = z1;

        if (progress > 0.001f)
        {
            var angleRad = ((progress + 1f) * 16f) * HeadingToRadians;
            var s = MathF.Sin(angleRad);
            var c = MathF.Cos(angleRad);
            var relX = x1 - x0;
            var relZ = z1 - z0;
            ex = x0 + relX * c - relZ * s;
            ez = z0 + relZ * c + relX * s;
        }

        dst.AddVerticalQuad(x0, z0, ex, ez, 0f, ceilH, 0f, 64f, 0f, 64f, progress > 0.001f ? Vec2.Zero : normalXZ, texId, flags);
    }
}
