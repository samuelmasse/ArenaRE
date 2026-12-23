namespace ArenaRE;

/// <summary>Pure player movement constants, bobbing/jump lookup tables, fixed-point trig, and speed formulas.</summary>
public static class PlayerMotorRules
{
    /// <summary>Standing eye elevation above floor level in world units (60).</summary>
    public const int StandingEyeHeight = 60;
    /// <summary>Effective horizontal player collision radius in world units (40).</summary>
    public const int PlayerCollisionRadius = 40;
    /// <summary>Default maximum raised-block step-up height (48).</summary>
    public const int MaxStepUp = 48;
    /// <summary>Timed spell flag bit protecting against indoor lava burn (Resist Fire).</summary>
    public const ushort TimedSpellFlagResistFire = 0b0000_0000_0000_0100;
    /// <summary>Timed spell flag bit enabling Levitation / Water Walking and muting footsteps.</summary>
    public const ushort TimedSpellFlagLevitate = 0b0000_0000_1000_0000;
    /// <summary>Player status flag bit indicating paralysis/held state.</summary>
    public const ushort PlayerStateHeld = 0b0000_0000_0100_0000;
    /// <summary>Player status flag bit indicating death.</summary>
    public const ushort PlayerStatusDead = 0b0000_0001_0000_0000;
    /// <summary>UI flag bit latched while keyboard directional movement is active on grounded ticks.</summary>
    public const ushort UiFlagArrowKeyActive = 0b0010_0000_0000_0000;
    /// <summary>Pending flag bit suppressing water-entry splash SFX until dry ground is reached.</summary>
    public const ushort PendingFlagSuppressSplash = 0b0000_0000_0000_0100;
    /// <summary>Pending flag bit indicating the player is aboard a boat.</summary>
    public const ushort PendingFlagInBoat = 0b0000_0000_0001_0000;
    /// <summary>Pending flag bit for Feather Fall / slow jump descent.</summary>
    public const ushort PendingFlagSlowJump = 0b0001_0000_0000_0000;
    /// <summary>Khajiit race index granted fast wall/ledge climbing.</summary>
    public const int RaceKhajiit = 6;
    /// <summary>Argonian race index granted double swim speed and full water turn rate.</summary>
    public const int RaceArgonian = 7;
    /// <summary>Acrobat class ID byte granted fast climb and slow/high jump.</summary>
    public const byte ClassByteAcrobat = 0xC9;
    /// <summary>Initial jump arc countdown ticks (10).</summary>
    public const int InitialJumpCounter = 10;
    /// <summary>Minimum walk speed injected by running jump (30).</summary>
    public const int RunningJumpMinSpeed = 30;
    /// <summary>Walk acceleration injected by running jump (192).</summary>
    public const int RunningJumpAccel = 192;
    /// <summary>Maximum fixed-point walk acceleration (256).</summary>
    public const int WalkAccelMax = 256;
    /// <summary>Per-tick acceleration ramp step while moving (32).</summary>
    public const int WalkAccelStepUp = 32;
    /// <summary>Per-tick acceleration decay step while stopped (64).</summary>
    public const int WalkAccelStepDown = 64;
    /// <summary>Initial vertical gravity velocity in world units per tick (4).</summary>
    public const int InitialFallSpeed = WorldMotorCarryover.InitialFallSpeed;
    /// <summary>Base vertical climb step per tick out of water or pits (6).</summary>
    public const int ClimbBaseStep = 6;
    /// <summary>Additional vertical climb step per tick for Khajiit or Acrobat (18).</summary>
    public const int ClimbFastExtra = 18;
    /// <summary>Anti-gravity grace frames granted after climbing onto a ledge (6).</summary>
    public const int ClimbGraceFrames = 6;
    /// <summary>Octagonal travel distance threshold between walk-bob steps (70).</summary>
    public const int WalkStepDistanceThreshold = 70;
    /// <summary>Maximum eye height at which Water Walking prevents chasm sinking (62).</summary>
    public const int WaterWalkMaxHeight = 62;
    /// <summary>Eye height threshold below which levitation bob maintains anti-gravity climb grace (70).</summary>
    public const int LevitationBobClimbThreshold = 70;
    /// <summary>Per-tick Magic Shield / HP drain when standing in indoor lava without Resist Fire (3).</summary>
    public const int LavaDrainStep = 3;
    /// <summary>.INF *ITEM ID identifying the boat flat pair (14).</summary>
    public const int BoatFlatItemId = 14;
    /// <summary>.INF @SOUND ID for swimming/rowing strokes (22).</summary>
    public const int SwimmingSoundId = 22;
    /// <summary>.INF @SOUND ID for entering water (23).</summary>
    public const int SplashSoundId = 23;
    /// <summary>Bitmask wrapping 0..511 compass headings.</summary>
    public const int HeadingMask = 0x01FF;
    /// <summary>Quarter turn in 0..511 heading units (128).</summary>
    public const int HeadingQuarterTurn = 0x0080;
    /// <summary>Half turn in 0..511 heading units (256).</summary>
    public const int HeadingHalfTurn = 0x0100;
    /// <summary>Cardinal heading axis-alignment tolerance (16).</summary>
    public const int HeadingAxisTolerance = 0x0010;
    /// <summary>Upper bound of axis-alignment band wrap (496).</summary>
    public const int HeadingAxisUpperBound = 0x01F0;

    private static readonly int[] JumpSteps = [-10, -8, -6, -4, -2, 2, 4, 6, 8, 10];
    private static readonly int[] LevBob = [2, 2, 2, 2, -2, -2, -2, -2];
    private static readonly int[] WalkBob = [0, 1, 1, 2, 3, 2, 1, 1];
    private static readonly int[] WaterBob = [1, 2, 3, 2, 1, 0, -1, -2, -1, 0, 1, 2, 1, 2, 1, 0];
    private static readonly int[] WaterEye = [-1, -2, -3, -2, -1, -2, -1, 0, -1, 0, 1, 2, 1, 0, -1, 0];

    /// <summary>10-step jump vertical delta table indexed by (JumpCounter - 1).</summary>
    public static ReadOnlySpan<int> JumpStepsTable => JumpSteps;
    /// <summary>8-step levitation vertical bob table.</summary>
    public static ReadOnlySpan<int> LevBobTable => LevBob;
    /// <summary>8-step walk horizon bob table.</summary>
    public static ReadOnlySpan<int> WalkBobTable => WalkBob;
    /// <summary>16-step water surface bob table.</summary>
    public static ReadOnlySpan<int> WaterBobTable => WaterBob;
    /// <summary>16-step water eye-horizon delta table.</summary>
    public static ReadOnlySpan<int> WaterEyeTable => WaterEye;

    /// <summary>Looks up 15-bit fixed-point sine and cosine for a 0..511 compass heading.</summary>
    public static (int Sin, int Cos) LookupTrig(ArenaTrigTables? trig, int heading)
    {
        var idx = heading & HeadingMask;

        if (trig.HasValue && (uint)idx < (uint)trig.Value.Sine.Length && (uint)idx < (uint)trig.Value.Cosine.Length)
            return (trig.Value.Sine[idx], trig.Value.Cosine[idx]);

        var rad = idx * (Math.PI * 2.0 / 512.0);
        var sinVal = Math.Clamp((int)Math.Round(Math.Sin(rad) * 32768.0), short.MinValue, short.MaxValue);
        var cosVal = Math.Clamp((int)Math.Round(Math.Cos(rad) * 32768.0), short.MinValue, short.MaxValue);
        return (sinVal, cosVal);
    }

    /// <summary>Computes the eye-behind-player camera world position offset by 30 units along the reverse heading.</summary>
    public static Vec3i ComputeCameraPosition(Vec3i position, int heading, bool hasSteppedPhysics, ArenaTrigTables? trig)
    {
        if (!hasSteppedPhysics)
            return position;

        var oppositeHeading = (heading + HeadingHalfTurn) & HeadingMask;
        var (sinVal, cosVal) = LookupTrig(trig, oppositeHeading);
        var dx = (short)((uint)(0x001E * sinVal) >> 16);
        var dy = (short)((uint)(0x001E * cosVal) >> 16);
        return new((ushort)(position.X + dx), (ushort)(position.Y + dy), position.Z);
    }

    /// <summary>Computes base walk speed and turn speed from Speed attribute and encumbrance byte.</summary>
    public static (int BaseWalkSpeed, int TurnSpeed) ComputeMovementSpeeds(int speedAttr256, int encumbranceByte)
    {
        var scaledBase = (speedAttr256 * 20) >> 8;
        var slowFactor = 256 - encumbranceByte;
        return (((scaledBase * slowFactor) >> 8) + 20, (scaledBase >> 1) + 13);
    }

    /// <summary>Computes movement speed with backward halving, swimming penalty, Argonian bonus, and 0..256 fraction.</summary>
    public static int ComputeWalkSpeed(
        int baseWalkSpeed,
        int fraction256,
        bool backward,
        bool inWater,
        bool inBoat,
        int raceIndex)
    {
        var speed = backward ? baseWalkSpeed >> 1 : baseWalkSpeed;

        if (inWater && !inBoat)
        {
            speed >>= 2;

            if (raceIndex == RaceArgonian)
                speed += speed;
        }

        return (int)(((uint)Math.Clamp(fraction256, 0, 256) * (uint)Math.Max(0, speed)) >> 8);
    }

    /// <summary>Computes heading delta from analog or keyboard turn input, applying water turn penalty for non-Argonians.</summary>
    public static int ComputeTurnDelta(float turnInput, int turnSpeed, bool inWater, int raceIndex, bool isMouseSteering)
    {
        var turnRate = inWater && raceIndex != RaceArgonian ? turnSpeed >> 1 : turnSpeed;

        if (turnInput < 0f)
        {
            var frac = Math.Clamp((int)MathF.Round(-turnInput * 256f), 0, 256);
            return -((frac * turnRate) >> 8);
        }

        var rightFrac = !isMouseSteering && turnInput >= 0.999f
            ? 246
            : Math.Clamp((int)MathF.Round(turnInput * 256f), 0, 256);
        return (rightFrac * turnRate) >> 8;
    }

    /// <summary>Nudges a falling coordinate toward the center of its 128-unit voxel cell when descending below eye height.</summary>
    public static int NudgeTowardCellCenter(int coord)
    {
        var inCell = coord & 0x7F;

        if (inCell < 0x32)
            inCell += 0x10;
        else if (inCell > 0x4E)
            inCell -= 0x10;
        else inCell = 0x40;

        return (coord & ~0x7F) | inCell;
    }

    /// <summary>Computes 0..256 directional fraction and travel heading for forward/backward movement input.</summary>
    public static (int Fraction256, bool Backward, int MoveHeading) ComputeForwardInput(
        float forwardInput,
        int heading,
        bool isMouseSteering,
        bool forceBackward)
    {
        var backward = forwardInput < 0f || forceBackward;
        var frac = !isMouseSteering && backward && forwardInput <= -0.999f
            ? 238
            : Math.Clamp((int)MathF.Round(MathF.Abs(forwardInput) * 256f), 0, 256);
        var moveHeading = backward ? (heading + HeadingHalfTurn) & HeadingMask : heading;
        return (frac, backward, moveHeading);
    }

    /// <summary>Computes 0..256 directional fraction and travel heading for strafe movement input.</summary>
    public static (int Fraction256, int MoveHeading) ComputeStrafeInput(
        float strafeInput,
        int heading,
        bool isMouseSteering,
        bool forceLeft)
    {
        var frac = !isMouseSteering && strafeInput >= 0.999f
            ? 250
            : Math.Clamp((int)MathF.Round(MathF.Abs(strafeInput) * 256f), 0, 256);
        var moveHeading = strafeInput < 0f || forceLeft
            ? (heading - HeadingQuarterTurn) & HeadingMask
            : (heading + HeadingQuarterTurn) & HeadingMask;
        return (frac, moveHeading);
    }

    /// <summary>Returns whether walk speed should be zeroed at the end of grounded control stepping.</summary>
    public static bool ShouldZeroWalkSpeed(PlayerMotorInput input, int walkAccel) =>
        (input.ViewportCursorRegion == 4 && !input.LeftReleasedInViewport)
        || (input.ViewportCursorRegion >= 0 && input.ViewportCursorRegion != 4 && walkAccel == 0 && !input.IsLeftMouseDown);

    /// <summary>Returns whether keyboard directional keys are actively driving movement on a grounded tick.</summary>
    public static bool HasKeyboardArrowInput(PlayerMotorInput input)
    {
        var hasMoveAxis = MathF.Abs(input.Forward) > 0.001f || MathF.Abs(input.Strafe) > 0.001f || MathF.Abs(input.Turn) > 0.001f;
        return !input.IsCoasting && !input.IsLeftMouseDown && hasMoveAxis;
    }

    /// <summary>Returns whether walk acceleration should decay at the end of the current frame.</summary>
    public static bool ShouldDecayWalkAccel(bool isLeftMouseDown, ushort uiFlags, int jumpCounter) =>
        !isLeftMouseDown && (uiFlags & UiFlagArrowKeyActive) == 0 && jumpCounter == 0;

    /// <summary>Evaluates grounded movement flags from <paramref name="input"/> for a ground control tick.</summary>
    public static (bool IsMouseFraction, bool HasForward, bool HasStrafe, bool HasTurn, bool MouseTurnFirst, bool MoveHeld)
        DecodeGroundControlFlags(PlayerMotorInput input)
    {
        var isMouseFraction = input.IsLeftMouseDown || input.IsCoasting;
        var hasForward = MathF.Abs(input.Forward) > 0.001f || (isMouseFraction && input.ViewportCursorRegion is 0 or 1 or 2 or 7);
        var hasStrafe = MathF.Abs(input.Strafe) > 0.001f || (isMouseFraction && input.ViewportCursorRegion is 6 or 8);
        var hasTurn = MathF.Abs(input.Turn) > 0.001f;
        var mouseTurnFirst = input.IsLeftMouseDown && input.ViewportCursorRegion is 0 or 2;
        return (isMouseFraction, hasForward, hasStrafe, hasTurn, mouseTurnFirst, !input.IsCoasting);
    }

    /// <summary>Arms a grounded standing or running jump on <paramref name="physics"/> when standing on solid ground.</summary>
    public static void ArmGroundedJump(PlayerMotorPhysics physics, int currentZ, ushort wallWord, ushort floorWord, bool isRunning)
    {
        if (currentZ < StandingEyeHeight)
            return;

        if (wallWord == 0 && floorWord >= LevelVoxelGrid.ChasmFloorThreshold)
            return;

        physics.JumpCounter = InitialJumpCounter;

        if (!isRunning || physics.WalkSpeed >= RunningJumpMinSpeed)
            return;

        physics.WalkSpeed = RunningJumpMinSpeed;
        physics.WalkAccel = RunningJumpAccel;
    }

    /// <summary>Applies one jump-arc vertical step and returns the horizontal speed and whether the jump counter decrements.</summary>
    public static (int HorizontalSpeed, bool DecrementCounter) AdvanceJumpStep(
        PlayerMotorPhysics physics,
        PlayerMotorPose pose,
        int ceilingHeight,
        byte strength,
        ushort pendingFlags,
        byte classByte)
    {
        physics.SetFlag(PlayerPhysicsFlags.NoFall, true);
        var nextZ = Math.Min(ceilingHeight, pose.Position.Z + JumpStepsTable[physics.JumpCounter - 1]);
        pose.Position = new(pose.Position.X, pose.Position.Y, nextZ);

        if (nextZ > 0)
            physics.RowTableEyeHeight = nextZ;

        var horizSpeed = ((physics.WalkSpeed & 0xFF) * strength) >> 7;
        var hasSlowJump = (pendingFlags & PendingFlagSlowJump) != 0 || classByte == ClassByteAcrobat;
        return (horizSpeed, !(hasSlowJump && (pose.FrameParity & 1) != 0));
    }

    /// <summary>Computes the next levitation Z elevation after stepping the 8-step bob table.</summary>
    public static int ComputeNextLevitationZ(int currentZ, int levBobStep)
    {
        var nextZ = currentZ + LevBobTable[levBobStep & 7];
        return nextZ < StandingEyeHeight ? nextZ + 8 : nextZ;
    }

    /// <summary>Looks up a sound asset filename in an .INF sound list by sound ID.</summary>
    public static string? FindInfSound(InfDescriptor inf, int soundId)
    {
        var entries = inf.Sounds;

        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].SoundId == soundId)
                return entries[i].AssetName;
        }

        return null;
    }
}
