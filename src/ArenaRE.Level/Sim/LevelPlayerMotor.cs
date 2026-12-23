namespace ArenaRE;

/// <summary>Player movement controller coordinating input dispatch, jumping, levitation, collision, and hazards.</summary>
[Level]
public class LevelPlayerMotor(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotorState state,
    LevelPlayerCollision collision,
    LevelPlayerHazards hazards)
{
    /// <summary>Standing eye elevation above floor level in world units (60).</summary>
    public const int StandingEyeHeight = PlayerMotorRules.StandingEyeHeight;
    /// <summary>Effective horizontal player collision radius in world units (40).</summary>
    public const int PlayerCollisionRadius = PlayerMotorRules.PlayerCollisionRadius;
    /// <summary>.INF *ITEM ID identifying the boat flat pair (14).</summary>
    public const int BoatFlatItemId = PlayerMotorRules.BoatFlatItemId;

    /// <summary>Gets player spatial pose, heading, frame parity, and stair trigger state.</summary>
    public PlayerMotorPose Pose => state.Pose;
    /// <summary>Gets vertical physics, acceleration, jump/climb counters, and water/boat flags.</summary>
    public PlayerMotorPhysics Physics => state.Physics;
    /// <summary>Gets walk/water/levitation bobbing and footstep state.</summary>
    public PlayerMotorBob Bob => state.Bob;
    /// <summary>Gets timed HUD, floor trigger, and status effect messages.</summary>
    public PlayerMotorMessages Messages => state.Messages;
    /// <summary>Gets weapon swing animation and red hurt-flash feedback state.</summary>
    public PlayerMotorFeedback Feedback => state.Feedback;

    /// <summary>Gets current player tile X coordinate.</summary>
    public int TileX => state.Pose.Position.X >> 7;
    /// <summary>Gets current player tile Y coordinate.</summary>
    public int TileY => state.Pose.Position.Y >> 7;
    /// <summary>Gets whether the player is currently settled in a water or lava chasm.</summary>
    public bool IsInWater => state.Physics.HasFlag(PlayerPhysicsFlags.InWater);
    /// <summary>Gets whether the player is swimming in water without levitation or a boat.</summary>
    public bool IsSwimming => IsInWater && !IsLevitating && !IsInBoat;
    /// <summary>Gets whether Levitation / Water Walking is active on the player.</summary>
    public bool IsLevitating => (session.Player.Status.TimedSpellFlags & PlayerMotorRules.TimedSpellFlagLevitate) != 0;
    /// <summary>Gets whether the player is currently falling under gravity.</summary>
    public bool IsFalling => state.Physics.HasFlag(PlayerPhysicsFlags.IsFalling);
    /// <summary>Gets whether the player is actively climbing out of a chasm or water.</summary>
    public bool IsClimbing => state.Physics.HasFlag(PlayerPhysicsFlags.IsClimbing);
    /// <summary>Gets whether a jump arc is currently in progress.</summary>
    public bool IsJumping => state.Physics.JumpCounter > 0;
    /// <summary>Gets whether the player receives Khajiit or Acrobat fast climbing.</summary>
    public bool HasFastClimb => session.Player.Identity.ClassByte == PlayerMotorRules.ClassByteAcrobat
        || session.Player.Identity.RaceIndex == PlayerMotorRules.RaceKhajiit;

    /// <summary>Gets the eye-behind-player camera world position.</summary>
    public Vec3i CameraPosition => PlayerMotorRules.ComputeCameraPosition(
        state.Pose.Position,
        state.Pose.Heading,
        state.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics),
        content.IsLoaded ? content.Catalog.TrigTables : (ArenaTrigTables?)null);

    /// <summary>Gets or sets world position (X, Y in 128-unit/tile grid, Z = eye height).</summary>
    public Vec3i Position
    {
        get => state.Pose.Position;
        set
        {
            state.Pose.Position = value;
            state.Physics.RowTableEyeHeight = 0;
        }
    }

    /// <summary>Gets or sets 0..511 compass heading (0=South +Y, 128=West +X, 256=North -Y, 384=East -X).</summary>
    public int Heading
    {
        get => state.Pose.Heading;
        set => state.Pose.Heading = value;
    }

    /// <summary>Gets or sets whether the player is currently riding a wilderness boat.</summary>
    public bool IsInBoat
    {
        get => state.Physics.HasFlag(PlayerPhysicsFlags.InBoat)
            || (session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagInBoat) != 0;
        set
        {
            state.Physics.SetFlag(PlayerPhysicsFlags.InBoat, value);
            session.State.Flags.PendingFlags = value
                ? (ushort)(session.State.Flags.PendingFlags | PlayerMotorRules.PendingFlagInBoat)
                : (ushort)(session.State.Flags.PendingFlags & ~PlayerMotorRules.PendingFlagInBoat);

            if (value)
                session.State.Carryover.IsWeaponDrawn = false;
        }
    }

    /// <summary>Gets or sets whether the player's weapon is drawn and ready.</summary>
    public bool IsWeaponDrawn
    {
        get => session.State.Carryover.IsWeaponDrawn;
        set => session.State.Carryover.IsWeaponDrawn = value && !IsInBoat;
    }

    /// <summary>Gets or sets the current water-bob table step (0..15) persisted on <see cref="WorldSession"/>.</summary>
    public int WaterBobStep
    {
        get => session.State.Carryover.Motor.WaterBobStep;
        set => session.State.Carryover.Motor.WaterBobStep = value;
    }

    /// <summary>Places the player cleanly at <paramref name="position"/> facing <paramref name="heading"/>.</summary>
    public void Place(Vec3i position, int heading)
    {
        var inBoat = (session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagInBoat) != 0;
        var inWater = position.Z < StandingEyeHeight && grid.GetChasmKind(position.X >> 7, position.Y >> 7) >= 2;
        var motorCarry = session.State.Carryover.Motor;
        state.ResetForPlacement(position, heading, inBoat, inWater, motorCarry.LastStepX, motorCarry.LastStepY);

        var levitateActive = grid.Meta.IsLoadedFromSave
            ? (session.State.Save.Meta.SavedLevelFlags & 0x0001) != 0
            : motorCarry.LevitateActive;
        SetLevitateActive(levitateActive);
        RefreshCachedMovementSpeeds();
        hazards.SyncClassicSoundListener();
    }

    /// <summary>Snapshots the player's current tile coordinate onto <see cref="LevelSoundQueue"/> for classic attenuation.</summary>
    public void SyncClassicSoundListener() => hazards.SyncClassicSoundListener();

    /// <summary>Sets the active levitation bob flag on both local physics state and session carryover.</summary>
    public void SetLevitateActive(bool active)
    {
        state.Physics.SetFlag(PlayerPhysicsFlags.LevitateActive, active);
        session.State.Carryover.Motor.LevitateActive = active;
    }

    /// <summary>Shows a timed top-banner HUD notification for <paramref name="ticks"/> ticks.</summary>
    public void ShowMessage(string text, int ticks) => state.Messages.ShowMessage(text, ticks);

    /// <summary>Zeroes walk acceleration on a 2x2 wilderness window shift.</summary>
    public void ResetWalkAcceleration() => state.Physics.WalkAccel = 0;

    /// <summary>Teleports world X/Y for a rest dream spawn and resets camera offset without resetting bobbing.</summary>
    public void TeleportDreamSpawn(int worldX, int worldY)
    {
        state.Pose.Position = new(worldX, worldY, state.Pose.Position.Z);
        state.Physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, false);
    }

    /// <summary>Sets the synchronous in-place dungeon floor reload handler invoked on stair wall contact.</summary>
    public void SetInPlaceFloorChangeHandler(Func<LevelTransitionKind, bool>? handler) =>
        state.InPlaceFloorChangeHandler = handler;

    /// <summary>Applies heading flip, walk-acceleration reset, and floor-text clear during in-place floor changes.</summary>
    public void ApplyInPlaceFloorChange(int newHeading)
    {
        state.Pose.Heading = newHeading;
        state.Physics.WalkAccel = 0;
        state.Messages.ClearLevelText();
    }

    /// <summary>Consumes and clears any pending walk-in stair direction (-1 = up, +1 = down, 0 = none).</summary>
    public int ConsumePendingStairDirection()
    {
        var dir = state.Pose.PendingStairDirection;
        state.Pose.PendingStairDirection = 0;
        return dir;
    }

    /// <summary>Resolves the active eye height for 3D floor and ceiling row table construction.</summary>
    public int ResolveRowTableEyeHeight(int currentEyeHeight)
    {
        var physics = state.Physics;

        if (physics.RowTableEyeHeight <= 0 && currentEyeHeight > 0)
            physics.RowTableEyeHeight = currentEyeHeight;

        return physics.RowTableEyeHeight > 0 ? physics.RowTableEyeHeight : currentEyeHeight;
    }

    /// <summary>Computes unit forward vector for current 0..511 heading (+sin, +cos).</summary>
    public (double Fx, double Fy) GetForwardVector()
    {
        var trig = content.IsLoaded ? content.Catalog.TrigTables : (ArenaTrigTables?)null;
        var (sinVal, cosVal) = PlayerMotorRules.LookupTrig(trig, state.Pose.Heading);
        return (sinVal / 32768.0, cosVal / 32768.0);
    }

    /// <summary>Requests a standing jump if currently grounded (or dismounts a boat into a jump).</summary>
    public void RequestJump() => RequestJump(false);

    /// <summary>Requests a standing or running jump.</summary>
    public void RequestJump(bool isRunning)
    {
        var physics = state.Physics;

        if (physics.JumpCounter != 0 || physics.ClimbCounter != 0)
            return;

        if (IsInBoat)
        {
            hazards.DismountBoat();
            physics.JumpCounter = PlayerMotorRules.InitialJumpCounter;
            return;
        }

        if (state.Pose.Position.Z < StandingEyeHeight)
            return;

        if (grid.GetWall(TileX, TileY) == 0 && grid.GetFloor(TileX, TileY) >= LevelVoxelGrid.ChasmFloorThreshold)
            return;

        physics.JumpCounter = PlayerMotorRules.InitialJumpCounter;

        if (!isRunning || physics.WalkSpeed >= PlayerMotorRules.RunningJumpMinSpeed)
            return;

        physics.WalkSpeed = PlayerMotorRules.RunningJumpMinSpeed;
        physics.WalkAccel = PlayerMotorRules.RunningJumpAccel;
    }

    /// <summary>Computes movement speed from base walk speed, backward halving, swimming penalty, and 0..256 fraction.</summary>
    public int ComputeWalkSpeed(int fraction256, bool backward)
    {
        var (baseWalk, _) = GetCurrentMovementSpeeds();
        return PlayerMotorRules.ComputeWalkSpeed(baseWalk, fraction256, backward, IsInWater, IsInBoat, session.Player.Identity.RaceIndex);
    }

    /// <summary>Updates distance-based walk head-bob and emits footsteps during pre-draw.</summary>
    public void StepWalkBobAndFootsteps() => hazards.UpdateWalkBobAndFootsteps();

    /// <summary>Re-evaluates vertical floor/chasm contact and falling state at the current pose.</summary>
    public void UpdateVerticalPhysics() => collision.UpdateVerticalPhysics();

    /// <summary>Advances movement, turning, jumping, climbing, gravity, hazards, and bobbing using directional inputs.</summary>
    public void StepTick(float forwardInput, float strafeInput, float turnInput) =>
        StepTick(new(forwardInput, strafeInput, turnInput, -1, false, false, false, false), true, true);

    /// <summary>Advances movement, turning, jumping, climbing, gravity, hazards, and bobbing by one 18.2 Hz tick.</summary>
    public void StepTick(PlayerMotorInput input, bool stepWalkBob, bool stepHudTextTimers)
    {
        if (stepHudTextTimers)
            state.Messages.StepTimers(new(CameraPosition.X >> 7, CameraPosition.Y >> 7));

        state.Feedback.StepHurtFlash();
        SyncBoatCarryover();

        if (hazards.CheckHeldDrowning() || session.Player.IsDead)
            return;

        var physics = state.Physics;
        physics.SetFlag(PlayerPhysicsFlags.LastLeftMouseDown, input.IsLeftMouseDown);

        if (physics.ClimbCounter > 0)
            physics.ClimbCounter--;

        if (physics.HasFlag(PlayerPhysicsFlags.LevitateActive))
            hazards.ApplyLevitationBob();

        physics.SetFlag(PlayerPhysicsFlags.IsClimbing, false);
        var isHeld = (session.Player.Status.StatusFlags & PlayerMotorRules.PlayerStateHeld) != 0;

        if (!StepJump(isHeld))
            StepAirOrGroundMovement(input, isHeld);

        state.Pose.PreVerticalPhysicsPosition = state.Pose.Position;
        collision.UpdateVerticalPhysics();

        if (PlayerMotorRules.ShouldDecayWalkAccel(input.IsLeftMouseDown, session.State.Flags.UiFlags, physics.JumpCounter))
            physics.WalkAccel = Math.Max(0, physics.WalkAccel - PlayerMotorRules.WalkAccelStepDown);

        hazards.UpdateWaterAreaFlats();
        SetLevitateActive(IsLevitating);
        hazards.TickLavaHazard();

        if (stepWalkBob)
            hazards.UpdateWalkBobAndFootsteps();

        physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, true);
        state.Pose.FrameParity ^= 1;
        var cam = CameraPosition;
        grid.RevealAutomapAround(cam.X >> 7, cam.Y >> 7, content);
    }

    private void SyncBoatCarryover()
    {
        var inBoat = (session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagInBoat) != 0;
        state.Physics.SetFlag(PlayerPhysicsFlags.InBoat, inBoat);

        if (inBoat)
            session.State.Carryover.IsWeaponDrawn = false;
    }

    /// <summary>Refreshes the cached base walk and turn speeds from current Speed and encumbrance.</summary>
    public void RefreshCachedMovementSpeeds() => state.Physics.CachedMovementSpeeds = PlayerMotorRules.ComputeMovementSpeeds(
        session.Player.Attributes.Attrs256[(int)PlayerAttribute.Speed], session.Player.Status.EncumbranceByte);

    private (int BaseWalkSpeed, int TurnSpeed) GetCurrentMovementSpeeds()
    {
        var cached = state.Physics.CachedMovementSpeeds;

        if (cached.BaseWalkSpeed > 0)
            return cached;

        RefreshCachedMovementSpeeds();
        return state.Physics.CachedMovementSpeeds;
    }

    private bool StepJump(bool isHeld)
    {
        var physics = state.Physics;
        physics.SetFlag(PlayerPhysicsFlags.NoFall, false);
        physics.SetFlag(PlayerPhysicsFlags.JumpCooldown, false);

        if (physics.JumpCounter == 0)
            return false;

        physics.SetFlag(PlayerPhysicsFlags.NoFall, true);
        var pose = state.Pose;
        var nextZ = Math.Min(grid.Meta.CeilingHeight, pose.Position.Z + PlayerMotorRules.JumpStepsTable[physics.JumpCounter - 1]);
        pose.Position = new(pose.Position.X, pose.Position.Y, nextZ);

        if (nextZ > 0)
            physics.RowTableEyeHeight = nextZ;

        var strength = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Strength];
        collision.WalkWithAccel(((physics.WalkSpeed & 0xFF) * strength) >> 7, pose.Heading, true, isHeld);
        physics.SetFlag(PlayerPhysicsFlags.JumpCooldown, true);

        var hasSlowJump = (session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagSlowJump) != 0
            || session.Player.Identity.ClassByte == PlayerMotorRules.ClassByteAcrobat;

        if (!(hasSlowJump && (pose.FrameParity & 1) != 0))
            physics.JumpCounter--;

        return true;
    }

    private void StepAirOrGroundMovement(PlayerMotorInput input, bool isHeld)
    {
        var physics = state.Physics;

        if (physics.HasFlag(PlayerPhysicsFlags.JumpCooldown))
        {
            physics.SetFlag(PlayerPhysicsFlags.JumpCooldown, false);

            if (state.Pose.Position.Z > 0)
                physics.RowTableEyeHeight = state.Pose.Position.Z;

            return;
        }

        if (physics.HasFlag(PlayerPhysicsFlags.IsFalling) || physics.JumpCounter != 0)
        {
            collision.WalkWithAccel(physics.WalkSpeed, state.Pose.Heading, input.IsLeftMouseDown, isHeld);
            return;
        }

        StepGroundControls(input, isHeld);

        if (state.Pose.Position.Z > 0)
            physics.RowTableEyeHeight = state.Pose.Position.Z;
    }

    private void StepGroundControls(PlayerMotorInput input, bool isHeld)
    {
        var hasArrowInput = PlayerMotorRules.HasKeyboardArrowInput(input);
        session.State.Flags.UiFlags = hasArrowInput
            ? (ushort)(session.State.Flags.UiFlags | PlayerMotorRules.UiFlagArrowKeyActive)
            : (ushort)(session.State.Flags.UiFlags & ~PlayerMotorRules.UiFlagArrowKeyActive);

        var isMouseFraction = input.IsLeftMouseDown || input.IsCoasting;
        var hasForward = MathF.Abs(input.Forward) > 0.001f || (isMouseFraction && input.ViewportCursorRegion is 0 or 1 or 2 or 7);
        var hasStrafe = MathF.Abs(input.Strafe) > 0.001f || (isMouseFraction && input.ViewportCursorRegion is 6 or 8);
        var hasTurn = MathF.Abs(input.Turn) > 0.001f;
        var mouseTurnFirst = input.IsLeftMouseDown && input.ViewportCursorRegion is 0 or 2;
        var moveHeld = !input.IsCoasting;
        var physics = state.Physics;
        physics.SetFlag(PlayerPhysicsFlags.LastNonCenterRegion, input.ViewportCursorRegion >= 0 && input.ViewportCursorRegion != 4);

        if (mouseTurnFirst && !isHeld && hasTurn)
            ApplyTurn(input.Turn, true);

        var stairTriggered = false;
        state.Pose.InPlaceFloorChangedThisMove = false;

        if (hasForward)
        {
            var (frac, backward, hdg) = PlayerMotorRules.ComputeForwardInput(
                input.Forward, state.Pose.Heading, isMouseFraction, isMouseFraction && input.ViewportCursorRegion == 7);
            physics.WalkSpeed = ComputeWalkSpeed(frac, backward);
            collision.WalkWithAccel(physics.WalkSpeed, hdg, moveHeld, isHeld);
            stairTriggered = state.Pose.PendingStairDirection != 0 || state.Pose.InPlaceFloorChangedThisMove;
        }

        if (hasStrafe && !stairTriggered)
        {
            var (frac, hdg) = PlayerMotorRules.ComputeStrafeInput(
                input.Strafe, state.Pose.Heading, isMouseFraction, isMouseFraction && input.ViewportCursorRegion == 6);
            physics.WalkSpeed = ComputeWalkSpeed(frac, false);
            collision.WalkWithAccel(physics.WalkSpeed, hdg, moveHeld, isHeld);
        }

        if (!mouseTurnFirst && !isHeld && hasTurn && !stairTriggered)
            ApplyTurn(input.Turn, input.IsLeftMouseDown);

        if (PlayerMotorRules.ShouldZeroWalkSpeed(input, physics.WalkAccel))
            physics.WalkSpeed = 0;

        if (input.JumpRequested && input.ViewportCursorRegion >= 0)
            RequestJump(input.RunningJump);
    }

    private void ApplyTurn(float turnInput, bool isMouseSteering) => state.Pose.Heading += PlayerMotorRules.ComputeTurnDelta(
        turnInput, GetCurrentMovementSpeeds().TurnSpeed, IsInWater, session.Player.Identity.RaceIndex, isMouseSteering);
}
