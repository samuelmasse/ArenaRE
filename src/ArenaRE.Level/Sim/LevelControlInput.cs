namespace ArenaRE;

/// <summary>Per-frame player movement, pointer, and interaction intent fed into <see cref="LevelSimulation"/>.</summary>
/// <param name="Motor">Movement, turning, jump, and viewport pointer state for <see cref="LevelPlayerMotor"/>.</param>
/// <param name="InteractPressed">Whether the player pressed the interact key or clicked center viewport.</param>
public readonly record struct LevelControlInput(
    PlayerMotorInput Motor,
    bool InteractPressed)
{
    /// <summary>Gets forward/backward movement intent (-1..1).</summary>
    public float Forward => Motor.Forward;

    /// <summary>Gets left/right strafe intent (-1..1).</summary>
    public float Strafe => Motor.Strafe;

    /// <summary>Gets left/right turn intent (-1..1).</summary>
    public float Turn => Motor.Turn;

    /// <summary>Gets whether a jump was requested on this frame.</summary>
    public bool JumpPressed => Motor.JumpRequested;

    /// <summary>Gets whether a running jump was requested on this frame.</summary>
    public bool RunningJump => Motor.RunningJump;
}
