namespace ArenaRE;

/// <summary>Per-tick movement, turning, viewport cursor, mouse, and jump inputs for <see cref="LevelPlayerMotor"/>.</summary>
public readonly record struct PlayerMotorInput
{
    private const byte FlagLeftMouseDown = 0b0000_0001;
    private const byte FlagLeftReleasedInViewport = 0b0000_0010;
    private const byte FlagJumpRequested = 0b0000_0100;
    private const byte FlagRunningJump = 0b0000_1000;
    private const byte FlagCoasting = 0b0001_0000;

    private readonly float forward;
    private readonly float strafe;
    private readonly float turn;
    private readonly int viewportCursorRegion;
    private readonly byte flags;

    /// <summary>Gets signed forward/backward movement input.</summary>
    public float Forward => forward;
    /// <summary>Gets signed left/right strafe input.</summary>
    public float Strafe => strafe;
    /// <summary>Gets signed yaw turn input.</summary>
    public float Turn => turn;
    /// <summary>Gets active 3x3 viewport cursor region index, or -1 outside viewport.</summary>
    public int ViewportCursorRegion => viewportCursorRegion;
    /// <summary>Gets whether the left mouse button is held down.</summary>
    public bool IsLeftMouseDown => (flags & FlagLeftMouseDown) != 0;
    /// <summary>Gets whether the left mouse button was released inside the viewport.</summary>
    public bool LeftReleasedInViewport => (flags & FlagLeftReleasedInViewport) != 0;
    /// <summary>Gets whether a jump was requested on this tick.</summary>
    public bool JumpRequested => (flags & FlagJumpRequested) != 0;
    /// <summary>Gets whether the requested jump is a running jump.</summary>
    public bool RunningJump => (flags & FlagRunningJump) != 0;
    /// <summary>Gets whether mouse-driven coasting deceleration is active.</summary>
    public bool IsCoasting => (flags & FlagCoasting) != 0;

    /// <summary>Creates a motor input frame with explicit coasting state.</summary>
    public PlayerMotorInput(
        float forward,
        float strafe,
        float turn,
        int viewportCursorRegion,
        bool isLeftMouseDown,
        bool leftReleasedInViewport,
        bool jumpRequested,
        bool runningJump,
        bool isCoasting)
        : this(
            forward,
            strafe,
            turn,
            viewportCursorRegion,
            PackFlags(isLeftMouseDown, leftReleasedInViewport, jumpRequested, runningJump, isCoasting))
    {
    }

    /// <summary>Creates a non-coasting motor input frame.</summary>
    public PlayerMotorInput(
        float forward,
        float strafe,
        float turn,
        int viewportCursorRegion,
        bool isLeftMouseDown,
        bool leftReleasedInViewport,
        bool jumpRequested,
        bool runningJump)
        : this(
            forward,
            strafe,
            turn,
            viewportCursorRegion,
            PackFlags(isLeftMouseDown, leftReleasedInViewport, jumpRequested, runningJump, false))
    {
    }

    private PlayerMotorInput(float forward, float strafe, float turn, int viewportCursorRegion, byte flags)
    {
        this.forward = forward;
        this.strafe = strafe;
        this.turn = turn;
        this.viewportCursorRegion = viewportCursorRegion;
        this.flags = flags;
    }

    /// <summary>Returns a copy of this input frame with <see cref="JumpRequested"/> cleared.</summary>
    public PlayerMotorInput WithoutJump() =>
        new(forward, strafe, turn, viewportCursorRegion, (byte)(flags & ~FlagJumpRequested));

    private static byte PackFlags(
        bool isLeftMouseDown,
        bool leftReleasedInViewport,
        bool jumpRequested,
        bool runningJump,
        bool isCoasting)
    {
        byte mask = 0;

        if (isLeftMouseDown)
            mask |= FlagLeftMouseDown;

        if (leftReleasedInViewport)
            mask |= FlagLeftReleasedInViewport;

        if (jumpRequested)
            mask |= FlagJumpRequested;

        if (runningJump)
            mask |= FlagRunningJump;

        if (isCoasting)
            mask |= FlagCoasting;

        return mask;
    }
}
