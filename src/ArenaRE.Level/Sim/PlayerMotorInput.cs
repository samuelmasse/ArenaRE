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
    bool RunningJump);
