namespace ArenaRE;

/// <summary>Places the player at level start points, stairs, or restored save poses and unsticks from solid walls.</summary>
[Level]
public class LevelStartPlacer(
    WorldSession session,
    LevelDescriptor descriptor,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor)
{
    /// <summary>Places the player after loading a hand-crafted MIF level, matching stair direction when arriving via stairs.</summary>
    public void PlaceAfterMifLoad(MifMap mif, InfDescriptor? inf, int floorIdx, int arrivalDirection, Vec2i? previousTile)
    {
        if (arrivalDirection > 0 || (arrivalDirection == 0 && floorIdx > mif.StartingLevelIndex))
        {
            if (!TryPlacePlayerAtStair(inf, true, previousTile))
                PlacePlayerAtStart(mif);
        }
        else if (arrivalDirection < 0 || (arrivalDirection == 0 && floorIdx < mif.StartingLevelIndex))
        {
            if (!TryPlacePlayerAtStair(inf, false, previousTile))
                PlacePlayerAtStart(mif);
        }
        else
        {
            PlacePlayerAtStart(mif);
        }
    }

    /// <summary>Places the player from saved engine state bytes, falling back to the MIF start point.</summary>
    public void PlaceFromSavedState(byte[] engineLevelState, MifMap? mif)
    {
        if (engineLevelState.Length >= DosSaveCodec.EngineLevelStateBytes)
        {
            var pose = DosEngineStateCodec.Read(engineLevelState).Pose;
            var pos = pose.PlayerPos;
            motor.Place(new(pos.X, pos.Y, Math.Max(LevelPlayerMotor.StandingEyeHeight, pos.Z)), pose.PlayerHeading & 0x1FF);
        }
        else if (mif != null)
        {
            PlacePlayerAtStart(mif);
        }
    }

    /// <summary>Places the player at the MIF start point with area-appropriate initial heading.</summary>
    public void PlacePlayerAtStart(MifMap mif)
    {
        var startX = LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits;
        var startY = LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits;

        if (mif.StartPoints.Count > 0 && (mif.StartPoints[0].X > 0 || mif.StartPoints[0].Y > 0))
        {
            startX = mif.StartPoints[0].X;
            startY = mif.StartPoints[0].Y;
        }

        var initialHeading = descriptor.AreaKind == ArenaAreaKind.Interior
            || descriptor.MifName.Equals("IMPPAL.MIF", StringComparison.OrdinalIgnoreCase)
            ? session.Geography.Outdoor.Heading & 0x1FF
            : 0;
        motor.Place(new(startX, startY, LevelPlayerMotor.StandingEyeHeight), initialHeading);
    }

    /// <summary>Relocates a standing player out of a full-height solid wall onto the first adjacent open tile.</summary>
    public void UnstickPlayerFromWallIfNeeded()
    {
        if (motor.Position.Z < 0)
            return;

        var tx = motor.TileX;
        var ty = motor.TileY;
        var wall = grid.GetWall(tx, ty);

        if (wall == 0 || ((wall >> 8) & 0xFF) != (wall & 0xFF))
            return;

        ReadOnlySpan<(int Dx, int Dy)> dirs = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        for (var i = 0; i < dirs.Length; i++)
        {
            var nx = tx + dirs[i].Dx;
            var ny = ty + dirs[i].Dy;

            if (!grid.InBounds(nx, ny))
                continue;

            var nw = grid.GetWall(nx, ny);

            if (nw == 0 || ((nw >> 8) & 0xFF) != (nw & 0xFF))
            {
                motor.Position = new((nx << 7) + 64, (ny << 7) + 64, motor.Position.Z);
                return;
            }
        }
    }

    /// <summary>Reveals the automap neighborhood around the player's current tile.</summary>
    public void RevealAutomapAtPlayer() => grid.RevealAutomapAround(motor.TileX, motor.TileY, session.Content);

    private bool TryPlacePlayerAtStair(InfDescriptor? inf, bool isLevelUpStair, Vec2i? preferredNearTile)
    {
        if (inf == null)
            return false;

        var targetTexId = isLevelUpStair ? inf.Metadata.LevelUpTextureId : inf.Metadata.LevelDownTextureId;

        if (targetTexId <= 0)
            return false;

        var bestStair = FindBestStairTile(targetTexId, preferredNearTile);

        if (!bestStair.HasValue)
            return false;

        var stair = bestStair.Value;
        ReadOnlySpan<(int Dx, int Dy, int AwayHeading)> candidates = [(0, 1, 0), (1, 0, 128), (0, -1, 256), (-1, 0, 384)];

        for (var i = 0; i < candidates.Length; i++)
        {
            var tx = stair.X + candidates[i].Dx;
            var ty = stair.Y + candidates[i].Dy;

            if (!grid.InBounds(tx, ty) || grid.IsTileBlocked(tx, ty, 0))
                continue;

            var wx = (tx << 7) + LevelVoxelGrid.TileHalfUnits;
            var wy = (ty << 7) + LevelVoxelGrid.TileHalfUnits;
            var heading = ChooseOpenStartHeading(tx, ty, candidates[i].AwayHeading);
            motor.Place(new(wx, wy, LevelPlayerMotor.StandingEyeHeight), heading);
            return true;
        }

        return false;
    }

    private Vec2i? FindBestStairTile(int targetTexId, Vec2i? preferredNearTile)
    {
        Vec2i? bestStair = null;
        var bestDist = int.MaxValue;
        var w = grid.Meta.MapSize.X;
        var h = grid.Meta.MapSize.Y;

        for (var ty = 0; ty < h; ty++)
        {
            var rowBase = ty << 7;

            for (var tx = 0; tx < w; tx++)
            {
                var wall = grid.WallPlane[rowBase + tx];

                if (LevelVoxelGrid.ClassifyWall(wall) != VoxelWallKind.SolidWall || (wall & 0x3F) != targetTexId)
                    continue;

                if (!preferredNearTile.HasValue)
                    return new(tx, ty);

                var dist = Math.Abs(tx - preferredNearTile.Value.X) + Math.Abs(ty - preferredNearTile.Value.Y);

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestStair = new(tx, ty);
                }
            }
        }

        return bestStair;
    }

    private int ChooseOpenStartHeading(int tx, int ty, int preferredHeading)
    {
        var (dx, dy) = (preferredHeading & 0x1FF) switch
        {
            128 => (1, 0),
            256 => (0, -1),
            384 => (-1, 0),
            _ => (0, 1),
        };

        if (!grid.IsTileBlocked(tx + dx, ty + dy, 0))
            return preferredHeading;

        if (!grid.IsTileBlocked(tx + 1, ty, 0))
            return 128;

        if (!grid.IsTileBlocked(tx, ty - 1, 0))
            return 256;

        if (!grid.IsTileBlocked(tx - 1, ty, 0))
            return 384;

        return 0;
    }
}
