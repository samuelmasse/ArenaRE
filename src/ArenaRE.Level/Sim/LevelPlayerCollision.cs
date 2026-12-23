namespace ArenaRE;

/// <summary>Handles 16x16 sub-tile player movement collision sliding, ledge climbing, stair triggers, and vertical gravity.</summary>
[Level]
public class LevelPlayerCollision(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelActorOccupancy occupancy,
    LevelPlayerMotorState state)
{
    private const int PitFloorHeight = -80;
    private const int CityWaterFloorHeight = -50;
    private const int IndoorWaterFloorHeight = -25;
    private const int ShallowWaterFloorHeight = -10;
    private const int WildBoatWaterFloorHeight = -1;

    /// <summary>Moves the player with acceleration ramp/decay along <paramref name="moveHeading"/>.</summary>
    public void WalkWithAccel(int speed, int moveHeading, bool moveHeld, bool isHeld)
    {
        if (isHeld)
            return;

        var physics = state.Physics;

        if (physics.JumpCounter == 0)
        {
            if (!moveHeld)
                physics.WalkAccel = Math.Max(0, physics.WalkAccel - PlayerMotorRules.WalkAccelStepDown);
            else if (physics.WalkAccel < PlayerMotorRules.WalkAccelMax)
                physics.WalkAccel = Math.Min(PlayerMotorRules.WalkAccelMax, physics.WalkAccel + PlayerMotorRules.WalkAccelStepUp);
        }

        var step = (int)((ushort)(speed * physics.WalkAccel) >> 8);
        StepPlayerMove(step, moveHeading);
    }

    /// <summary>Steps the player along <paramref name="moveHeading"/> using fixed-point trig and 3-candidate sliding.</summary>
    public int StepPlayerMove(int speed, int moveHeading)
    {
        var pose = state.Pose;
        var oldX = pose.Position.X;
        var oldY = pose.Position.Y;

        var doubledSpeed = (short)(ushort)(speed + speed);
        var trig = content.IsLoaded ? content.Catalog.TrigTables : (ArenaTrigTables?)null;
        var (sinVal, cosVal) = PlayerMotorRules.LookupTrig(trig, moveHeading);
        var stepX = (short)((uint)(doubledSpeed * sinVal) >> 16);
        var stepY = (short)((uint)(doubledSpeed * cosVal) >> 16);

        var newX = oldX + stepX;
        var newY = oldY + stepY;
        pose.PreResolvePosition = new(newX, newY, pose.Position.Z);
        var candidateIdx = ResolveMove(newX, newY, oldX, oldY, out var resX, out var resY);
        pose.Position = new(resX, resY, pose.Position.Z);
        return candidateIdx;
    }

    /// <summary>Updates vertical standing surface, chasm depths, exponential gravity fall, cell center nudge, and water bob.</summary>
    public void UpdateVerticalPhysics()
    {
        var pose = state.Pose;
        var physics = state.Physics;
        var bob = state.Bob;
        physics.SetFlag(PlayerPhysicsFlags.InWater, false);
        physics.SetFlag(PlayerPhysicsFlags.IsFalling, false);
        bob.WaterBobOffset = 0;
        bob.WaterEyeDelta = 0;

        var targetFloor = ComputeTargetFloor(pose.Position, out var inWater);
        physics.FloorHeight = targetFloor;

        var heightNow = pose.Position.Z;

        if (targetFloor < heightNow)
        {
            if (physics.HasFlag(PlayerPhysicsFlags.IsClimbing)
                || physics.ClimbCounter != 0
                || physics.HasFlag(PlayerPhysicsFlags.NoFall))
            {
                return;
            }

            if (StepVerticalFall(targetFloor, heightNow))
                return;
        }

        SettleOnFloor(targetFloor, inWater);
    }

    private int ComputeTargetFloor(Vec3i pos, out bool inWater)
    {
        inWater = false;
        var tx = pos.X >> 7;
        var ty = pos.Y >> 7;
        var wallWord = grid.GetWall(tx, ty);
        var curHeight = pos.Z;
        var physics = state.Physics;

        if (curHeight >= PlayerMotorRules.StandingEyeHeight && wallWord != 0)
        {
            if ((wallWord >> 8) != (wallWord & 0xFF))
            {
                if (grid.TryGetWallStandingHeight(wallWord, curHeight, out var surfaceHeight, out _))
                    physics.FloorHeight = surfaceHeight;

                return physics.FloorHeight;
            }

            return PlayerMotorRules.StandingEyeHeight;
        }

        var floorWord = grid.GetFloor(tx, ty);
        var isWaterWalking = physics.HasFlag(PlayerPhysicsFlags.LevitateActive);
        var isWaterWalkSupported = isWaterWalking && curHeight >= 0 && curHeight <= PlayerMotorRules.WaterWalkMaxHeight;

        if (floorWord < LevelVoxelGrid.ChasmFloorThreshold || isWaterWalkSupported)
            return PlayerMotorRules.StandingEyeHeight;

        if ((floorWord >> 8) == 0x0C)
            return PitFloorHeight;

        inWater = true;
        var inBoat = physics.HasFlag(PlayerPhysicsFlags.InBoat);

        if (!grid.Meta.IsOutdoorSky)
            return inBoat ? ShallowWaterFloorHeight : IndoorWaterFloorHeight;

        return grid.Meta.AreaKind == ArenaAreaKind.Wilderness
            ? (inBoat ? WildBoatWaterFloorHeight : ShallowWaterFloorHeight)
            : CityWaterFloorHeight;
    }

    private bool StepVerticalFall(int targetFloor, int heightNow)
    {
        var pose = state.Pose;
        var physics = state.Physics;
        physics.SetFlag(PlayerPhysicsFlags.IsFalling, true);
        var motorCarry = session.State.Carryover.Motor;
        var fallSpeed = motorCarry.FallSpeed;
        var nextHeight = heightNow - fallSpeed;

        if (targetFloor >= nextHeight)
            return false;

        if ((pose.FrameParity & 1) != 0)
            motorCarry.FallSpeed = Math.Min(0x7FFF, fallSpeed << 1);

        if (heightNow == nextHeight)
            return true;

        var px = pose.Position.X;
        var py = pose.Position.Y;

        if (nextHeight < PlayerMotorRules.StandingEyeHeight)
        {
            px = PlayerMotorRules.NudgeTowardCellCenter(px);
            py = PlayerMotorRules.NudgeTowardCellCenter(py);
        }

        pose.Position = new(px, py, nextHeight);

        if (nextHeight > 0)
            physics.RowTableEyeHeight = nextHeight;

        return true;
    }

    private void SettleOnFloor(int targetFloor, bool inWater)
    {
        var pose = state.Pose;
        var physics = state.Physics;
        var motorCarry = session.State.Carryover.Motor;

        if (pose.Position.Z != targetFloor)
        {
            pose.Position = new(pose.Position.X, pose.Position.Y, targetFloor);

            if (targetFloor > 0)
                physics.RowTableEyeHeight = targetFloor;

            motorCarry.FallSpeed = PlayerMotorRules.InitialFallSpeed;
        }

        if (!inWater)
            return;

        physics.SetFlag(PlayerPhysicsFlags.InWater, true);
        var bobStep = motorCarry.WaterBobStep;

        if ((pose.FrameParity & 1) != 0)
            motorCarry.WaterBobStep = (bobStep + 1) & 0x0F;

        state.Bob.WaterBobOffset = PlayerMotorRules.WaterBobTable[bobStep];
        state.Bob.WaterEyeDelta = PlayerMotorRules.WaterEyeTable[bobStep];
    }

    private int ResolveMove(int newX, int newY, int oldX, int oldY, out int outX, out int outY)
    {
        if (newX >= 0 && newY >= 0 && grid.InBounds(newX >> 7, newY >> 7) && occupancy.IsCreatureBlocking(newX, newY))
        {
            outX = oldX;
            outY = oldY;
            return 3;
        }

        var levelChangedThisMove = false;
        state.Pose.InPlaceFloorChangedThisMove = false;

        for (var cand = 0; cand < 3; cand++)
        {
            var candX = cand == 2 ? oldX : newX;
            var candY = cand == 1 ? oldY : newY;
            var decision = TestMoveCandidate(candX, candY, oldX, oldY, ref levelChangedThisMove);

            if (decision == 0)
            {
                outX = candX;
                outY = candY;
                return cand;
            }

            if (decision == 1)
            {
                outX = oldX;
                outY = oldY;
                return 3;
            }
        }

        outX = oldX;
        outY = oldY;
        return 3;
    }

    private int TestMoveCandidate(int candX, int candY, int oldX, int oldY, ref bool levelChangedThisMove)
    {
        if (candX < 0 || candY < 0 || !grid.InBounds(candX >> 7, candY >> 7))
            return 2;

        var pose = state.Pose;
        var physics = state.Physics;
        var sampled = grid.SampleCollisionCell(
            candX,
            candY,
            pose.Position.Z,
            false,
            false,
            false,
            physics.HasFlag(PlayerPhysicsFlags.InBoat));

        if (sampled.CellValue == 0)
            return 0;

        if ((sampled.CellValue & 0x80) == 0 && pose.Position.Z >= PlayerMotorRules.StandingEyeHeight)
        {
            CheckMoveTrigger(sampled.CellValue, ref levelChangedThisMove);
            physics.SetFlag(PlayerPhysicsFlags.IsClimbing, false);
            return 2;
        }

        physics.SetFlag(PlayerPhysicsFlags.IsClimbing, false);

        if (pose.Position.Z >= PlayerMotorRules.StandingEyeHeight)
            return 2;

        var deltaX = candX - oldX;
        var deltaY = candY - oldY;

        if (Math.Abs(deltaX) >= Math.Abs(deltaY))
        {
            var rotated = (pose.Heading - PlayerMotorRules.HeadingQuarterTurn) & PlayerMotorRules.HeadingMask;
            return TryClimbOut(deltaX < 0, rotated, candX, candY);
        }

        return TryClimbOut(deltaY < 0, pose.Heading, candX, candY);
    }

    private void CheckMoveTrigger(byte cellByte, ref bool levelChangedThisMove)
    {
        var inf = grid.Meta.Inf;

        if (inf == null || levelChangedThisMove)
            return;

        var meta = inf.Metadata;
        var pose = state.Pose;
        var tx = pose.Position.X >> 7;
        var ty = pose.Position.Y >> 7;

        if (meta.LevelUpTextureId > 0 && cellByte == (byte)meta.LevelUpTextureId)
        {
            if (grid.IsFacingWallByte(tx, ty, pose.Heading, cellByte))
            {
                if (state.InPlaceFloorChangeHandler?.Invoke(LevelTransitionKind.StairsUp) == true)
                {
                    levelChangedThisMove = true;
                    pose.InPlaceFloorChangedThisMove = true;
                }
                else pose.PendingStairDirection = -1;
            }

            return;
        }

        if (meta.LevelDownTextureId > 0 && cellByte == (byte)meta.LevelDownTextureId)
        {
            if (!grid.Meta.IsNoDescend && grid.IsFacingWallByte(tx, ty, pose.Heading, cellByte))
            {
                if (state.InPlaceFloorChangeHandler?.Invoke(LevelTransitionKind.StairsDown) == true)
                {
                    levelChangedThisMove = true;
                    pose.InPlaceFloorChangedThisMove = true;
                }
                else pose.PendingStairDirection = 1;
            }
        }
    }

    private int TryClimbOut(bool reverseHeading, int heading, int candX, int candY)
    {
        var adjustedHeading = reverseHeading ? ((heading - PlayerMotorRules.HeadingHalfTurn) & PlayerMotorRules.HeadingMask) : heading;

        if (adjustedHeading >= PlayerMotorRules.HeadingAxisTolerance && adjustedHeading < PlayerMotorRules.HeadingAxisUpperBound)
            return 2;

        var physics = state.Physics;
        var above = grid.SampleCollisionCell(candX, candY, PlayerMotorRules.StandingEyeHeight);

        if (above.CellValue != 0 || physics.HasFlag(PlayerPhysicsFlags.InBoat))
            return 2;

        var hasFastClimb = session.Player.Identity.ClassByte == PlayerMotorRules.ClassByteAcrobat
            || session.Player.Identity.RaceIndex == PlayerMotorRules.RaceKhajiit;
        var pose = state.Pose;
        var nextZ = pose.Position.Z + PlayerMotorRules.ClimbBaseStep + (hasFastClimb ? PlayerMotorRules.ClimbFastExtra : 0);
        pose.Position = new(pose.Position.X, pose.Position.Y, nextZ);

        if (nextZ > 0)
            physics.RowTableEyeHeight = nextZ;

        if (nextZ >= PlayerMotorRules.StandingEyeHeight)
        {
            pose.Position = new(pose.Position.X, pose.Position.Y, PlayerMotorRules.StandingEyeHeight);
            physics.ClimbCounter = PlayerMotorRules.ClimbGraceFrames;
            return nextZ == PlayerMotorRules.StandingEyeHeight ? 0 : 2;
        }

        physics.SetFlag(PlayerPhysicsFlags.IsClimbing, true);
        return 1;
    }
}
