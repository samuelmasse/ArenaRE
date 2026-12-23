namespace ArenaRE;

/// <summary>Pure Classic ring-order depth-pull and door-edge occlusion helpers for Modern 3D sprites.</summary>
public static class LevelVulkanSpriteDepthHelper
{
    /// <summary>Pulls a projectile or impact sprite inside an occluding wall voxel forward to the hit wall face.</summary>
    public static float ComputeWallImpactDepthPull(
        LevelVoxelGrid grid, ReadOnlySpan<ushort> wallPlane, in SpriteBuildContext ctx,
        float wx, float wz, out float rayScale)
    {
        rayScale = 1f;
        var col = (int)MathF.Floor(wx / LevelVoxelGrid.TileUnits);
        var row = (int)MathF.Floor(wz / LevelVoxelGrid.TileUnits);

        if (!grid.InBounds(col, row) || !LevelRenderMath.IsNeighborOccluding(wallPlane[(row << 7) | col]))
            return 0f;

        var dx = wx - ctx.CamXZ.X;
        var dz = wz - ctx.CamXZ.Y;
        var minX = col * (float)LevelVoxelGrid.TileUnits;
        var maxX = minX + LevelVoxelGrid.TileUnits;
        var minZ = row * (float)LevelVoxelGrid.TileUnits;
        var maxZ = minZ + LevelVoxelGrid.TileUnits;
        var tEnterX = MathF.Abs(dx) > 0.001f
            ? MathF.Min((minX - ctx.CamXZ.X) / dx, (maxX - ctx.CamXZ.X) / dx)
            : float.NegativeInfinity;
        var tEnterZ = MathF.Abs(dz) > 0.001f
            ? MathF.Min((minZ - ctx.CamXZ.Y) / dz, (maxZ - ctx.CamXZ.Y) / dz)
            : float.NegativeInfinity;
        var tEnter = MathF.Max(0f, MathF.Max(tEnterX, tEnterZ));
        var fwdDepth = dx * ctx.CamFwdXZ.X + dz * ctx.CamFwdXZ.Y;

        if (tEnter <= 0.02f || tEnter >= 1f || fwdDepth <= 4f)
            return 0f;

        var targetFwd = ComputeWallImpactTargetFwd(
            grid, wallPlane, in ctx, col, row, dx, dz, minX, maxX, minZ, maxZ, tEnterX >= tEnterZ, tEnter * fwdDepth);
        var pull = MathF.Max(0f, fwdDepth - targetFwd);
        rayScale = Math.Clamp(targetFwd / fwdDepth, 0.1f, 1f);
        return pull;
    }

    private static float ComputeWallImpactTargetFwd(
        LevelVoxelGrid grid, ReadOnlySpan<ushort> wallPlane, in SpriteBuildContext ctx,
        int col, int row, float dx, float dz, float minX, float maxX, float minZ, float maxZ,
        bool enterXFace, float hitFwd)
    {
        var faceX = dx > 0f ? minX : maxX;
        var faceZ = dz > 0f ? minZ : maxZ;
        var corner0Fwd = enterXFace
            ? (faceX - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (minZ - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y
            : (minX - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (faceZ - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y;
        var corner1Fwd = enterXFace
            ? (faceX - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (maxZ - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y
            : (maxX - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (faceZ - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y;
        var closerStep = corner1Fwd < corner0Fwd ? 1 : -1;
        var nbCol = enterXFace ? col : col + closerStep;
        var nbRow = enterXFace ? row + closerStep : row;
        var hasContinuingWall = grid.InBounds(nbCol, nbRow)
            && LevelRenderMath.IsNeighborOccluding(wallPlane[(nbRow << 7) | nbCol]);
        var targetFwd = MathF.Min(hitFwd - 0.5f, MathF.Min(corner0Fwd, corner1Fwd) - 1.5f);

        if (hasContinuingWall)
        {
            var faceCos = MathF.Max(0.25f, MathF.Abs(enterXFace ? ctx.CamFwdXZ.X : ctx.CamFwdXZ.Y));
            var faceSin = MathF.Abs(enterXFace ? ctx.CamFwdXZ.Y : ctx.CamFwdXZ.X);
            targetFwd = MathF.Min(targetFwd, hitFwd - 0.5f - MathF.Min(64f, (52f * faceSin) / faceCos));
        }

        return MathF.Max(20f, targetFwd);
    }

    /// <summary>Pulls a cardinal Ring 1 or Ring 2 large flat forward past same-ring diagonal walls drawn earlier in Classic.</summary>
    public static float ComputeCardinalFlatCornerPull(
        LevelVoxelGrid grid, ReadOnlySpan<ushort> wallPlane, in SpriteBuildContext ctx,
        int col, int row, int wx, int wz)
    {
        var relCol = col - ctx.PlayerTile.X;
        var relRow = row - ctx.PlayerTile.Y;
        var ring = Math.Abs(relCol) + Math.Abs(relRow);

        if ((relCol != 0 && relRow != 0) || ring is < 1 or > 2 || !grid.InBounds(ctx.PlayerTile.X, ctx.PlayerTile.Y))
            return 0f;

        if (wallPlane[(ctx.PlayerTile.Y << 7) | ctx.PlayerTile.X] != 0)
            return 0f;

        var stepCol = Math.Sign(relCol);
        var stepRow = Math.Sign(relRow);

        if (ring == 2)
        {
            var midCol = ctx.PlayerTile.X + stepCol;
            var midRow = ctx.PlayerTile.Y + stepRow;

            if (!grid.InBounds(midCol, midRow) || wallPlane[(midRow << 7) | midCol] != 0)
                return 0f;
        }

        var flatFwd = (wx - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (wz - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y;

        if (flatFwd <= 32f)
            return 0f;

        var minWallZ = flatFwd;
        var found = false;

        for (var side = -1; side <= 1; side += 2)
        {
            found |= TryUpdateCardinalNeighborWallDepth(
                grid, wallPlane, in ctx, col, row, relCol, relRow, ring, stepCol, stepRow, side, ref minWallZ);
        }

        if (!found || minWallZ >= flatFwd)
            return 0f;

        return MathF.Max(0f, flatFwd - MathF.Max(28f, minWallZ - 2f));
    }

    private static bool TryUpdateCardinalNeighborWallDepth(
        LevelVoxelGrid grid, ReadOnlySpan<ushort> wallPlane, in SpriteBuildContext ctx,
        int col, int row, int relCol, int relRow, int ring, int stepCol, int stepRow, int side, ref float minWallZ)
    {
        var nbCol = relCol == 0 ? col + side : col;
        var nbRow = relRow == 0 ? row + side : row;

        if (!grid.InBounds(nbCol, nbRow) || !LevelRenderMath.IsNeighborOccluding(wallPlane[(nbRow << 7) | nbCol]))
            return false;

        if (ring == 2)
        {
            var closerNbCol = nbCol - stepCol;
            var closerNbRow = nbRow - stepRow;

            if (grid.InBounds(closerNbCol, closerNbRow)
                && LevelRenderMath.IsNeighborOccluding(wallPlane[(closerNbRow << 7) | closerNbCol]))
                return false;
        }

        var x0 = nbCol * (float)LevelVoxelGrid.TileUnits;
        var x1 = x0 + LevelVoxelGrid.TileUnits;
        var z0 = nbRow * (float)LevelVoxelGrid.TileUnits;
        var z1 = z0 + LevelVoxelGrid.TileUnits;
        var faceZ = relRow > 0 ? z0 : z1;
        var faceX = relCol > 0 ? x0 : x1;
        var c0Z = relCol == 0
            ? (x0 - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (faceZ - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y
            : (faceX - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (z0 - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y;
        var c1Z = relCol == 0
            ? (x1 - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (faceZ - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y
            : (faceX - ctx.CamXZ.X) * ctx.CamFwdXZ.X + (z1 - ctx.CamXZ.Y) * ctx.CamFwdXZ.Y;

        if (c0Z > 24f && c0Z < minWallZ)
            minWallZ = c0Z;

        if (c1Z > 24f && c1Z < minWallZ)
            minWallZ = c1Z;

        return true;
    }

    /// <summary>Clips a wall-impact sprite inside a corner cell against an adjacent same-ring open cardinal door.</summary>
    public static Vec2i ComputeCornerDoorClipX(
        LevelVoxelGrid grid, LevelRenderSnapshot snapshot, ReadOnlySpan<ushort> wallPlane,
        in SpriteBuildContext ctx, float wx, float wz)
    {
        var col = (int)MathF.Floor(wx / LevelVoxelGrid.TileUnits);
        var row = (int)MathF.Floor(wz / LevelVoxelGrid.TileUnits);
        var clipMin = int.MinValue;
        var clipMax = int.MaxValue;

        if (col == ctx.PlayerTile.X || row == ctx.PlayerTile.Y)
            return new(clipMin, clipMax);

        var heading = ((int)MathF.Round(ctx.Camera.HeadingSteps)) & 0x01FF;
        var camXi = (int)ctx.Camera.CamX;
        var camZi = (int)ctx.Camera.CamZ;

        for (var axis = 0; axis < 2; axis++)
        {
            var nbCol = axis == 0 ? col - Math.Sign(col - ctx.PlayerTile.X) : col;
            var nbRow = axis == 1 ? row - Math.Sign(row - ctx.PlayerTile.Y) : row;

            if (!grid.InBounds(nbCol, nbRow))
                continue;

            var nbWord = wallPlane[(nbRow << 7) | nbCol];

            if ((nbWord >> 12) != 0xB || ((nbWord >> 9) & 0x07) == 0)
                continue;

            var sharedX = nbCol < col ? col << 7 : nbCol > col ? (col + 1) << 7 : (col < ctx.PlayerTile.X ? (col + 1) << 7 : col << 7);
            var sharedZ = nbRow < row ? row << 7 : nbRow > row ? (row + 1) << 7 : (row < ctx.PlayerTile.Y ? (row + 1) << 7 : row << 7);
            var (sx, sz) = snapshot.RotateXZ(heading, (short)(sharedX - camXi), (short)(sharedZ - camZi));
            var (dx, dz) = snapshot.RotateXZ(heading, (short)((nbCol << 7) + 64 - camXi), (short)((nbRow << 7) + 64 - camZi));

            if (sz <= LevelRasterConstants.SpriteMinDepth || dz <= LevelRasterConstants.SpriteMinDepth)
                continue;

            var splitX = LevelRenderConstants.ViewCenterX + ((sx * LevelRenderConstants.ProjScaleX) / sz);
            var doorCenterX = LevelRenderConstants.ViewCenterX + ((dx * LevelRenderConstants.ProjScaleX) / dz);

            if (doorCenterX > splitX)
                clipMax = Math.Min(clipMax, splitX);
            else if (doorCenterX < splitX)
                clipMin = Math.Max(clipMin, splitX);
        }

        return new(clipMin, clipMax);
    }

    /// <summary>Computes Classic same-cell slot paint-order depth pull when multiple actors occupy one voxel cell.</summary>
    public static float ComputeSameCellSlotPull(
        LevelRenderSnapshot snapshot,
        IReadOnlyList<ActorFrameSnapshot> prevs,
        int index,
        Vec3 pos,
        in SpriteBuildContext ctx)
    {
        var cellCol = (int)pos.X >> 7;
        var cellRow = (int)pos.Y >> 7;
        var heading = ((int)MathF.Round(ctx.Camera.HeadingSteps)) & 0x01FF;
        var camXi = (int)ctx.Camera.CamX;
        var camZi = (int)ctx.Camera.CamZ;
        var (_, myZ) = snapshot.RotateXZ(heading, (short)((int)pos.X - camXi), (short)((int)pos.Y - camZi));

        if (myZ <= LevelRasterConstants.SpriteMinDepth)
            return 0f;

        var minEarlierZ = (int)myZ;

        for (var j = 0; j < index; j++)
        {
            var other = prevs[j];

            if ((other.Position.X >> 7) != cellCol || (other.Position.Y >> 7) != cellRow)
                continue;

            var (_, otherZ) = snapshot.RotateXZ(heading, (short)(other.Position.X - camXi), (short)(other.Position.Y - camZi));

            if (otherZ > LevelRasterConstants.SpriteMinDepth && otherZ < minEarlierZ)
                minEarlierZ = otherZ;
        }

        return minEarlierZ < myZ ? (myZ - minEarlierZ) + 0.5f : 0f;
    }

    /// <summary>Returns whether an occluding wall sits near the player or flat so radial push avoids open-terrain floor clipping.</summary>
    public static bool HasNearbyOccludingWallForWideFlat(
        LevelVoxelGrid grid, ReadOnlySpan<ushort> wallPlane, in SpriteBuildContext ctx, int col, int row)
    {
        for (var dr = -1; dr <= 1; dr++)
        {
            for (var dc = -1; dc <= 1; dc++)
            {
                if (dc == 0 && dr == 0)
                    continue;

                var pc = ctx.PlayerTile.X + dc;
                var pr = ctx.PlayerTile.Y + dr;

                if (grid.InBounds(pc, pr) && LevelRenderMath.IsNeighborOccluding(wallPlane[(pr << 7) | pc]))
                    return true;
            }
        }

        for (var side = 0; side < 4; side++)
        {
            var fc = side switch { 1 => col + 1, 3 => col - 1, _ => col };
            var fr = side switch { 0 => row - 1, 2 => row + 1, _ => row };

            if (grid.InBounds(fc, fr) && LevelRenderMath.IsNeighborOccluding(wallPlane[(fr << 7) | fc]))
                return true;
        }

        return false;
    }

    /// <summary>Returns whether a MAP1 flat at <c>(col, row)</c> is hidden behind two opaque neighbors facing the player.</summary>
    public static bool IsWallFlatOccludedByNeighbors(
        LevelVoxelGrid grid, ReadOnlySpan<ushort> wallPlane, in SpriteBuildContext ctx, int col, int row)
    {
        var nsRow = row >= ctx.PlayerTile.Y ? row - 1 : row + 1;
        var ewCol = col >= ctx.PlayerTile.X ? col - 1 : col + 1;
        return IsOpaqueWallNeighbor(grid, wallPlane, col, nsRow) && IsOpaqueWallNeighbor(grid, wallPlane, ewCol, row);
    }

    private static bool IsOpaqueWallNeighbor(LevelVoxelGrid grid, ReadOnlySpan<ushort> wallPlane, int col, int row)
    {
        if (!grid.InBounds(col, row))
            return false;

        var nb = wallPlane[(row << 7) | col];
        return (byte)(nb & 0xFF) == (byte)(nb >> 8) && ((short)nb > 0 || (nb >> 12) == 0xD);
    }
}
