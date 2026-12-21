namespace ArenaRE;

/// <summary>Handles actor line-of-sight checks, 3-candidate collision sliding, chase sidestepping, and townsfolk respawn.</summary>
[Level]
public class LevelAiNavigation(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    WildernessWindowState wildState,
    LevelAiSlotPool pool)
{
    /// <summary>Tests Bresenham line-of-sight from smaller-Y endpoint using wall sight blocking.</summary>
    public bool HasLineOfSight(int fromTileX, int fromTileY, int toTileX, int toTileY)
    {
        var startX = fromTileX;
        var startY = fromTileY;
        var endX = toTileX;
        var endY = toTileY;

        if (startY >= endY)
        {
            (startX, endX) = (endX, startX);
            (startY, endY) = (endY, startY);
        }

        var deltaY = endY - startY;
        var deltaX = endX - startX;
        var stepX = deltaX < 0 ? -1 : 1;

        if (deltaX < 0)
            deltaX = -deltaX;
        else if (deltaX == 0 && deltaY == 0)
            return true;

        return deltaX >= deltaY
            ? TraceLineMajorX(startX, startY, deltaX, deltaY, stepX)
            : TraceLineMajorY(startX, startY, deltaY, deltaX, stepX);
    }

    /// <summary>Tests whether wall tile (<paramref name="tx"/>, <paramref name="ty"/>) blocks actor line-of-sight.</summary>
    public bool WallBlocksSight(int tx, int ty)
    {
        if (!grid.InBounds(tx, ty))
            return true;

        var word = grid.GetWall(tx, ty);

        if (word == 0)
            return false;

        if ((short)word > 0)
            return true;

        return (word >> 12) switch
        {
            0x0D => true,
            0x09 => (word & 0x0100) == 0,
            0x08 => IsFlatSolid(word & 0xFF),
            0x0B => (word & 0x0E00) == 0,
            _ => false,
        };
    }

    /// <summary>Updates and returns whether <paramref name="ent"/> has clear line-of-sight to the player camera.</summary>
    public bool CheckActorSeesPlayer(EntMutIdx ent)
    {
        var cam = motor.CameraPosition;
        var sees = HasLineOfSight(cam.X >> 7, cam.Y >> 7, ent.Position.X >> 7, ent.Position.Y >> 7);

        if (sees)
            ent.ActorFlags |= ActorBehaviorFlags.SeesPlayer;
        else ent.ActorFlags &= ~ActorBehaviorFlags.SeesPlayer;

        return sees;
    }

    /// <summary>Tests whether <paramref name="ent"/> may stand at (<paramref name="worldX"/>, <paramref name="worldY"/>).</summary>
    public bool CanActorStandAt(EntMutIdx ent, int worldX, int worldY)
    {
        var maxX = grid.Meta.MapSize.X << 7;
        var maxY = grid.Meta.MapSize.Y << 7;

        if (worldX < 0 || worldY < 0 || worldX >= maxX || worldY >= maxY)
            return false;

        var sq = LevelAiRules.PackTileSquare(worldX, worldY);
        var renderedTile = motor.Pose.RenderedPlayerTile;

        if (sq == ((renderedTile.Y << 7) | renderedTile.X))
            return false;

        var isFlyer = (ent.Flags & LevelEntFlags.Flying) != 0 || ent.Position.Z != 0;

        if (!isFlyer && grid.GetFloor(worldX >> 7, worldY >> 7) >= LevelVoxelGrid.ChasmFloorThreshold)
            return false;

        return !pool.IsSquareOccupied(sq);
    }

    /// <summary>Steps <paramref name="ent"/> along <paramref name="heading"/> using 3-candidate collision sliding.</summary>
    public ActorMoveOutcome MoveActorStep(EntMutIdx ent, int heading, int speed)
    {
        var (sinVal, cosVal) = LookupTrig(heading & LevelAiRules.HeadingMask);
        var stepScale = (short)(ushort)(speed + speed);
        var oldX = ent.Position.X;
        var oldY = ent.Position.Y;
        var targetX = oldX + (short)((uint)(stepScale * sinVal) >> 16);
        var targetY = oldY + (short)((uint)(stepScale * cosVal) >> 16);
        var blockRaised = grid.Meta.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.StartDungeon or ArenaAreaKind.Interior;
        var openedDoor = false;
        var resX = oldX;
        var resY = oldY;

        for (var cand = 0; cand < 3; cand++)
        {
            var candX = cand == 2 ? oldX : targetX;
            var candY = cand == 1 ? oldY : targetY;

            if (candX < 0 || candY < 0 || !grid.InBounds(candX >> 7, candY >> 7))
                continue;

            var sampled = grid.SampleCollisionCell(
                candX, candY, LevelVoxelGrid.StandingHeight, true, blockRaised, true, false);

            if (sampled.CellValue != 0)
                continue;

            if (sampled.OpenedDoor)
            {
                PlayCreatureOpenedDoorSound(sampled.OpenedDoorTile);
                openedDoor = true;
            }

            resX = candX;
            resY = candY;
            break;
        }

        return new(resX, resY, CanActorStandAt(ent, resX, resY), openedDoor);
    }

    /// <summary>Computes a chase step with left/right sidestepping when forward progress is blocked.</summary>
    public (int NextX, int NextY) ComputeChaseStep(EntMutIdx ent, int speed)
    {
        var heading = ent.Heading;
        var forward = MoveActorStep(ent, heading, speed);

        if (!forward.CanStand)
            return (forward.WorldX, forward.WorldY);

        if (LevelAiRules.ApproxDist(ent.Position, new(forward.WorldX, forward.WorldY, ent.Position.Z)) >= (speed >> 2))
        {
            ent.Position = new(forward.WorldX, forward.WorldY, ent.Position.Z);
            return (forward.WorldX, forward.WorldY);
        }

        var left = MoveActorStep(ent, (heading + LevelAiRules.SidestepAngleDelta) & LevelAiRules.HeadingMask, speed);
        var right = MoveActorStep(ent, (heading - LevelAiRules.SidestepAngleDelta) & LevelAiRules.HeadingMask, speed);
        var leftX = left.CanStand ? left.WorldX : LevelAiRules.NoSidestepSentinel;
        var leftY = left.CanStand ? left.WorldY : LevelAiRules.NoSidestepSentinel;
        var rightX = right.CanStand ? right.WorldX : LevelAiRules.NoSidestepSentinel;
        var rightY = right.CanStand ? right.WorldY : LevelAiRules.NoSidestepSentinel;

        var pickLeft = LevelAiRules.ApproxDistOrigin(leftX, leftY) < LevelAiRules.ApproxDistOrigin(rightX, rightY);
        var pickedX = pickLeft ? leftX : rightX;
        var pickedY = pickLeft ? leftY : rightY;

        if (pickedX == LevelAiRules.NoSidestepSentinel && pickedY == LevelAiRules.NoSidestepSentinel)
            return (ent.Position.X, ent.Position.Y);

        ent.Position = new(pickedX, pickedY, ent.Position.Z);
        return (pickedX, pickedY);
    }

    /// <summary>Tests whether the cardinal tile ahead of walking townsfolk <paramref name="ent"/> is blocked.</summary>
    public bool IsSquareAheadBlocked(EntMutIdx ent)
    {
        var (dx, dy) = LevelAiRules.AheadTileDeltas[(ent.Heading >> 7) & 3];
        var packWord = (((ent.Position.Y >> 7) & 0xFF) << 7) | ((ent.Position.X >> 7) & 0x7F);
        var aheadWord = (packWord + (dy << 7) + dx) & 0x7FFF;

        if (pool.IsSquareOccupied(aheadWord))
            return true;

        return IsAheadWordBlocked(aheadWord);
    }

    private bool IsAheadWordBlocked(int wordOffset)
    {
        if (wordOffset < 0x4000)
            return IsSquareBlocked(wordOffset & 0x7F, wordOffset >> 7);

        if (wordOffset < 0x4008)
            return (wordOffset & 7) is not (0 or 2 or 6 or 7);

        var floorIdx = wordOffset - 0x4008;
        return grid.InBounds(floorIdx & 0x7F, floorIdx >> 7);
    }

    /// <summary>Tests whether tile (<paramref name="tx"/>, <paramref name="ty"/>) has a wall or chasm.</summary>
    public bool IsSquareBlocked(int tx, int ty) =>
        !grid.InBounds(tx, ty)
        || grid.GetWall(tx, ty) != 0
        || grid.GetFloor(tx, ty) >= LevelVoxelGrid.ChasmFloorThreshold;

    /// <summary>Repositions a distant townsperson onto a clear street tile near the player.</summary>
    public bool RespawnActorNearPlayer(EntMutIdx ent)
    {
        var rng = session.Rng;
        var px = motor.CameraPosition.X;
        var py = motor.CameraPosition.Y;
        var maxX = grid.Meta.MapSize.X << 7;
        var maxY = grid.Meta.MapSize.Y << 7;

        for (var attempt = 0; attempt < LevelAiRules.MaxRespawnAttempts; attempt++)
        {
            var (sinVal, cosVal) = LookupTrig(rng.Next() & LevelAiRules.HeadingMask);
            var distX = (rng.Next() & LevelAiRules.RespawnRangeMask) + LevelAiRules.RespawnRangeMin;
            var stepX = (short)((uint)(distX * sinVal) >> 16);
            var distY = (rng.Next() & LevelAiRules.RespawnRangeMask) + LevelAiRules.RespawnRangeMin;
            var stepY = (short)((uint)(distY * cosVal) >> 16);
            var candX = (ushort)(px + stepX);
            var candY = (ushort)(py + stepY);

            if ((short)candX < 0 || (short)candX >= (short)maxX || (short)candY < 0 || (short)candY >= (short)maxY)
                continue;

            var centeredX = (candX & ~0x7F) + 64;
            var centeredY = (candY & ~0x7F) + 64;

            if (IsSquareBlocked(centeredX >> 7, centeredY >> 7))
                continue;

            ent.Position = new(centeredX, centeredY, ent.Position.Z);
            var roll = rng.Next();
            ent.PaletteSeed = (ushort)(roll & 0x7FFF);
            ent.Heading = roll & 0x0180;
            return true;
        }

        return false;
    }

    /// <summary>Returns whether the wilderness quadrant containing the camera holds an inhabited settlement block.</summary>
    public bool IsWildQuarterInhabited()
    {
        var quarterIdx = (motor.CameraPosition.Y >= LevelAiRules.WildQuarterBoundary ? 2 : 0)
            + (motor.CameraPosition.X >= LevelAiRules.WildQuarterBoundary ? 1 : 0);
        var window = wildState.LoadedWindowBlocks;

        if ((uint)quarterIdx >= (uint)window.Length)
            return false;

        var blockId = window[quarterIdx];
        var inhabited = content.Catalog.Tables.Domains.LevelSim.WorldGen.InhabitedWildBlockList;

        for (var i = 0; i < inhabited.Length; i++)
        {
            if (inhabited[i] == blockId)
                return true;
        }

        return false;
    }

    private bool TraceLineMajorX(int curX, int curY, int major, int minor, int stepX)
    {
        var err = -major;

        for (var step = 0; step <= major; step++)
        {
            if (WallBlocksSight(curX, curY))
                return false;

            err += minor;

            if (err >= 0)
            {
                err -= major;
                curY++;

                if (WallBlocksSight(curX, curY))
                    return false;
            }

            curX += stepX;
        }

        return true;
    }

    private bool TraceLineMajorY(int curX, int curY, int major, int minor, int stepX)
    {
        var err = -major;

        for (var step = 0; step <= major; step++)
        {
            if (WallBlocksSight(curX, curY))
                return false;

            err += minor;

            if (err >= 0)
            {
                err -= major;
                curX += stepX;

                if (WallBlocksSight(curX, curY))
                    return false;
            }

            curY++;
        }

        return true;
    }

    private void PlayCreatureOpenedDoorSound(Vec2i doorTile)
    {
        var doorWord = grid.GetWall(doorTile.X, doorTile.Y);
        var doorPos = new Vec3i(doorTile.X * 128 + 64, doorTile.Y * 128 + 64, 48);
        var doorTileWord = ((doorTile.Y & 0xFF) << 8) | ((doorTile.X & 0x7F) << 1);
        var (doorSfx, doorSoundId) = ((doorWord >> 6) & 3) switch
        {
            0 => ("OPENDOOR.VOC", 6),
            1 => ("PORTC.VOC", 14),
            2 => ("GRIND.VOC", 15),
            _ => ((string?)null, -1),
        };

        if (doorSfx != null)
            sounds.EnqueueSpatial(doorSfx, doorPos, 0.80f, LevelSoundQueue.AutoPriority, doorSoundId, doorTileWord);
    }

    private bool IsFlatSolid(int flatId)
    {
        var inf = grid.Meta.Inf;
        return inf != null && (uint)flatId < (uint)inf.Flats.Count && inf.Flats[flatId].IsSolid;
    }

    private (int Sin, int Cos) LookupTrig(int angle)
    {
        var idx = angle & LevelAiRules.HeadingMask;
        var trig = content.Catalog.TrigTables;
        return (trig.Sine[idx], trig.Cosine[idx]);
    }
}
