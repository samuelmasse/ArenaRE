namespace ArenaRE;

/// <summary>Active thunderstorm lightning bolt frame, variant, sky coordinates, and trigger flags.</summary>
public struct LevelSkyLightningState
{
    /// <summary>Current lightning frame index (0..2, or -1 when inactive).</summary>
    public int BoltFrameIndex;
    /// <summary>Active bolt sprite variant index (0..5).</summary>
    public int BoltVariant;
    /// <summary>Sky circle X coordinate of the active bolt.</summary>
    public ushort BoltWorldX;
    /// <summary>Sky circle Y coordinate of the active bolt.</summary>
    public ushort BoltWorldY;
    /// <summary>Suppresses advancing frame 0 on the same tick the bolt spawned.</summary>
    public bool LightningJustTriggered;
    /// <summary>Whether a thunder sound effect is pending after frame 2 completes.</summary>
    public bool PendingThunderSound;
}
