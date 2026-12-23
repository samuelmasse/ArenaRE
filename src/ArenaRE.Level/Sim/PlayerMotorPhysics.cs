namespace ArenaRE;

/// <summary>Vertical physics, acceleration, jump/climb counters, and water/boat flags for the active player.</summary>
public class PlayerMotorPhysics
{
    private int floorHeight = PlayerMotorRules.StandingEyeHeight;
    private int walkSpeed;
    private int walkAccel;
    private int jumpCounter;
    private int climbCounter;
    private int rowTableEyeHeight;
    private PlayerPhysicsFlags flags;
    private (int BaseWalkSpeed, int TurnSpeed) cachedMovementSpeeds;

    /// <summary>Gets whether active left-mouse viewport steering suppresses nearby townsfolk idle greetings.</summary>
    public bool SuppressesTownsfolkGreet =>
        HasFlag(PlayerPhysicsFlags.LastNonCenterRegion) && HasFlag(PlayerPhysicsFlags.LastLeftMouseDown) && walkSpeed != 0;

    /// <summary>Gets or sets the active floor target eye height.</summary>
    public int FloorHeight
    {
        get => floorHeight;
        set => floorHeight = value;
    }

    /// <summary>Gets or sets the latest commanded walk speed.</summary>
    public int WalkSpeed
    {
        get => walkSpeed;
        set => walkSpeed = value;
    }

    /// <summary>Gets or sets fixed-point walk acceleration in 0..256.</summary>
    public int WalkAccel
    {
        get => walkAccel;
        set => walkAccel = value;
    }

    /// <summary>Gets or sets remaining jump arc countdown ticks.</summary>
    public int JumpCounter
    {
        get => jumpCounter;
        set => jumpCounter = value;
    }

    /// <summary>Gets or sets remaining post-climb anti-gravity grace ticks.</summary>
    public int ClimbCounter
    {
        get => climbCounter;
        set => climbCounter = value;
    }

    /// <summary>Gets or sets the cached eye height last used to rebuild the 3D floor/ceiling row tables.</summary>
    public int RowTableEyeHeight
    {
        get => rowTableEyeHeight;
        set => rowTableEyeHeight = value;
    }

    /// <summary>Gets or sets the cached movement speeds last refreshed by the frame speed update.</summary>
    public (int BaseWalkSpeed, int TurnSpeed) CachedMovementSpeeds
    {
        get => cachedMovementSpeeds;
        set => cachedMovementSpeeds = value;
    }

    /// <summary>Gets or sets combined physics flags.</summary>
    public PlayerPhysicsFlags Flags
    {
        get => flags;
        set => flags = value;
    }

    /// <summary>Returns whether <paramref name="flag"/> is set.</summary>
    public bool HasFlag(PlayerPhysicsFlags flag) => (flags & flag) != 0;

    /// <summary>Sets or clears <paramref name="flag"/>.</summary>
    public void SetFlag(PlayerPhysicsFlags flag, bool value) =>
        flags = value ? flags | flag : flags & ~flag;
}
