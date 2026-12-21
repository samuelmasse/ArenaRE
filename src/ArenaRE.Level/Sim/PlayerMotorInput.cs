namespace ArenaRE;

/// <summary>Per-tick movement, turning, viewport cursor, mouse, and jump inputs for <see cref="LevelPlayerMotor"/>.</summary>
public readonly record struct PlayerMotorInput(
    float Forward,
    float Strafe,
    float Turn,
    int ViewportCursorRegion,
    bool IsLeftMouseDown,
    bool LeftReleasedInViewport,
    bool JumpRequested,
    bool RunningJump,
    bool IsCoasting)
{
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
            isLeftMouseDown,
            leftReleasedInViewport,
            jumpRequested,
            runningJump,
            false)
    {
    }
}
