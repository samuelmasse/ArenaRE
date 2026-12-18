namespace ArenaRE;

/// <summary>Boolean state flags for player vertical physics, water/boat status, and jump/climb phase.</summary>
[Flags]
public enum PlayerPhysicsFlags : byte
{
    /// <summary>No physics flags set.</summary>
    None = 0,
    /// <summary>Player is currently settled in a water or lava chasm.</summary>
    InWater = 1 << 0,
    /// <summary>Player was in water on the previous tick (controls splash and flat swap transitions).</summary>
    WasInWater = 1 << 1,
    /// <summary>Player is currently riding a wilderness boat.</summary>
    InBoat = 1 << 2,
    /// <summary>Player is currently falling under gravity.</summary>
    IsFalling = 1 << 3,
    /// <summary>Player is actively climbing out of a chasm or water.</summary>
    IsClimbing = 1 << 4,
    /// <summary>Gravity is temporarily suppressed during a jump tick.</summary>
    NoFall = 1 << 5,
    /// <summary>One-tick post-jump landing cooldown is active.</summary>
    JumpCooldown = 1 << 6,
    /// <summary>Physics has stepped at least once since placement (enables camera eye-behind-player offset).</summary>
    HasSteppedPhysics = 1 << 7,
}
