namespace ArenaRE;

/// <summary>Spatial pose, heading, frame parity, and pending stair direction for the active player.</summary>
public class PlayerMotorPose
{
    private Vec3i position;
    private Vec3i preResolvePosition;
    private Vec3i preVerticalPhysicsPosition;
    private Vec2i renderedPlayerTile;
    private int heading;
    private int frameParity;
    private int pendingStairDirection;
    private bool inPlaceFloorChangedThisMove;

    /// <summary>Gets or sets world position (X, Y in 128-unit/tile grid, Z = eye height).</summary>
    public Vec3i Position
    {
        get => position;
        set => position = value;
    }

    /// <summary>Gets or sets the pre-resolution player position computed before collision sliding.</summary>
    public Vec3i PreResolvePosition
    {
        get => preResolvePosition;
        set => preResolvePosition = value;
    }

    /// <summary>Gets or sets player position after input movement and bobbing, before vertical floor settling.</summary>
    public Vec3i PreVerticalPhysicsPosition
    {
        get => preVerticalPhysicsPosition;
        set => preVerticalPhysicsPosition = value;
    }

    /// <summary>Gets or sets the last rendered player tile captured during 3D rendering.</summary>
    public Vec2i RenderedPlayerTile
    {
        get => renderedPlayerTile;
        set => renderedPlayerTile = value;
    }

    /// <summary>Gets or sets 0..511 compass heading (0=South +Y, 128=West +X, 256=North -Y, 384=East -X).</summary>
    public int Heading
    {
        get => heading;
        set => heading = value & PlayerMotorRules.HeadingMask;
    }

    /// <summary>Gets or sets the alternating 1-bit frame parity counter.</summary>
    public int FrameParity
    {
        get => frameParity;
        set => frameParity = value;
    }

    /// <summary>Gets or sets pending walk-in stair direction (-1 = up, +1 = down, 0 = none).</summary>
    public int PendingStairDirection
    {
        get => pendingStairDirection;
        set => pendingStairDirection = value;
    }

    /// <summary>Gets or sets whether a synchronous in-place floor change occurred during the current move.</summary>
    public bool InPlaceFloorChangedThisMove
    {
        get => inPlaceFloorChangedThisMove;
        set => inPlaceFloorChangedThisMove = value;
    }
}
