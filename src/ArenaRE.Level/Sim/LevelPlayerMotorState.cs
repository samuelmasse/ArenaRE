namespace ArenaRE;

/// <summary>Shared level-scoped player motor state groups accessed by movement, collision, hazards, and rendering.</summary>
[Level]
public class LevelPlayerMotorState
{
    private readonly PlayerMotorPose pose = new();
    private readonly PlayerMotorPhysics physics = new();
    private readonly PlayerMotorBob bob = new();
    private readonly PlayerMotorMessages messages = new();
    private readonly PlayerMotorFeedback feedback = new();
    private Func<LevelTransitionKind, bool>? inPlaceFloorChangeHandler;

    /// <summary>Gets spatial pose, heading, frame parity, and stair trigger state.</summary>
    public PlayerMotorPose Pose => pose;
    /// <summary>Gets vertical physics, acceleration, jump/climb counters, and water/boat flags.</summary>
    public PlayerMotorPhysics Physics => physics;
    /// <summary>Gets walk/water/levitation bobbing and footstep state.</summary>
    public PlayerMotorBob Bob => bob;
    /// <summary>Gets timed HUD, floor trigger, and status effect messages.</summary>
    public PlayerMotorMessages Messages => messages;
    /// <summary>Gets weapon swing animation and hurt-flash feedback state.</summary>
    public PlayerMotorFeedback Feedback => feedback;

    /// <summary>Gets or sets the synchronous in-place floor change callback invoked during collision resolution.</summary>
    public Func<LevelTransitionKind, bool>? InPlaceFloorChangeHandler
    {
        get => inPlaceFloorChangeHandler;
        set => inPlaceFloorChangeHandler = value;
    }

    /// <summary>Resets pose, physics, and bobbing state for a fresh player placement.</summary>
    public void ResetForPlacement(Vec3i position, int heading, bool inBoat, bool inWater, int lastStepX, int lastStepY)
    {
        pose.Position = position;
        pose.PreVerticalPhysicsPosition = position;
        pose.RenderedPlayerTile = new(position.X >> 7, position.Y >> 7);
        pose.Heading = heading;
        pose.PendingStairDirection = 0;
        pose.InPlaceFloorChangedThisMove = false;

        physics.FloorHeight = PlayerMotorRules.StandingEyeHeight;
        physics.JumpCounter = 0;
        physics.ClimbCounter = 0;
        physics.WalkAccel = 0;
        physics.WalkSpeed = 0;
        physics.RowTableEyeHeight = 0;

        var flags = inBoat ? PlayerPhysicsFlags.InBoat : PlayerPhysicsFlags.None;

        if (inWater)
            flags |= PlayerPhysicsFlags.InWater | PlayerPhysicsFlags.WasInWater;

        physics.Flags = flags;
        bob.ResetForPlacement(lastStepX, lastStepY);
    }

    /// <summary>Teleports world X/Y for a rest dream spawn and resets camera offset without resetting bobbing.</summary>
    public void TeleportDreamSpawn(int worldX, int worldY)
    {
        pose.Position = new(worldX, worldY, pose.Position.Z);
        physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, false);
    }

    /// <summary>Applies heading flip, walk-acceleration reset, and floor-text clear during in-place floor changes.</summary>
    public void ApplyInPlaceFloorChange(int newHeading)
    {
        pose.Heading = newHeading;
        physics.WalkAccel = 0;
        messages.ClearLevelText();
    }

    /// <summary>Consumes and clears any pending walk-in stair direction (-1 = up, +1 = down, 0 = none).</summary>
    public int ConsumePendingStairDirection()
    {
        var dir = pose.PendingStairDirection;
        pose.PendingStairDirection = 0;
        return dir;
    }

    /// <summary>Resolves the active eye height for 3D floor and ceiling row table construction.</summary>
    public int ResolveRowTableEyeHeight(int currentEyeHeight)
    {
        if (physics.RowTableEyeHeight <= 0 && currentEyeHeight > 0)
            physics.RowTableEyeHeight = currentEyeHeight;

        return physics.RowTableEyeHeight > 0 ? physics.RowTableEyeHeight : currentEyeHeight;
    }
}
