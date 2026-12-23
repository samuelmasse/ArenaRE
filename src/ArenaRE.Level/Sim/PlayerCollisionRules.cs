namespace ArenaRE;

/// <summary>Pure floor/chasm depth, fixed-point move delta, and ledge-climb step rules for player collision.</summary>
public static class PlayerCollisionRules
{
    public const int PitFloorHeight = -80;
    public const int CityWaterFloorHeight = -50;
    public const int IndoorWaterFloorHeight = -25;
    public const int ShallowWaterFloorHeight = -10;
    public const int WildBoatWaterFloorHeight = -1;

    /// <summary>Computes the 2D fixed-point displacement for a player move step along <paramref name="moveHeading"/>.</summary>
    public static (int StepX, int StepY) ComputeMoveDelta(ArenaTrigTables? trig, int speed, int moveHeading)
    {
        var doubledSpeed = (short)(ushort)(speed + speed);
        var (sinVal, cosVal) = PlayerMotorRules.LookupTrig(trig, moveHeading);
        var stepX = (short)((uint)(doubledSpeed * sinVal) >> 16);
        var stepY = (short)((uint)(doubledSpeed * cosVal) >> 16);
        return (stepX, stepY);
    }

    /// <summary>Resolves floor or chasm standing height and water flag from a tile's floor word and area context.</summary>
    public static int ComputeFloorChasmHeight(
        ushort floorWord,
        int curHeight,
        bool isWaterWalking,
        bool inBoat,
        bool isOutdoorSky,
        ArenaAreaKind areaKind,
        out bool inWater)
    {
        inWater = false;
        var isWaterWalkSupported = isWaterWalking && curHeight >= 0 && curHeight <= PlayerMotorRules.WaterWalkMaxHeight;

        if (floorWord < LevelVoxelGrid.ChasmFloorThreshold || isWaterWalkSupported)
            return PlayerMotorRules.StandingEyeHeight;

        if ((floorWord >> 8) == 0x0C)
            return PitFloorHeight;

        inWater = true;

        if (!isOutdoorSky)
            return inBoat ? ShallowWaterFloorHeight : IndoorWaterFloorHeight;

        return areaKind == ArenaAreaKind.Wilderness
            ? (inBoat ? WildBoatWaterFloorHeight : ShallowWaterFloorHeight)
            : CityWaterFloorHeight;
    }

    /// <summary>Returns whether a player heading satisfies the axis alignment requirement to climb out of a chasm.</summary>
    public static bool CanClimbOutAtHeading(bool reverseHeading, int heading)
    {
        var adjustedHeading = reverseHeading
            ? ((heading - PlayerMotorRules.HeadingHalfTurn) & PlayerMotorRules.HeadingMask)
            : heading;
        return adjustedHeading < PlayerMotorRules.HeadingAxisTolerance
            || adjustedHeading >= PlayerMotorRules.HeadingAxisUpperBound;
    }

    /// <summary>Computes the next vertical position after one climb-out tick for the player's class and race.</summary>
    public static int ComputeClimbNextZ(int currentZ, byte classByte, int raceIndex)
    {
        var hasFastClimb = classByte == PlayerMotorRules.ClassByteAcrobat || raceIndex == PlayerMotorRules.RaceKhajiit;
        return currentZ + PlayerMotorRules.ClimbBaseStep + (hasFastClimb ? PlayerMotorRules.ClimbFastExtra : 0);
    }
}
