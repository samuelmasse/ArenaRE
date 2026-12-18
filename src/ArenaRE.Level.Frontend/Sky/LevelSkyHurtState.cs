namespace ArenaRE;

/// <summary>Active hurt-display mode, roll-shake progression, cross-hatch flag, and motor sync markers.</summary>
public struct LevelSkyHurtState
{
    /// <summary>Active hurt-display mode (0 normal roll, 1 severe roll, 2 cross-hatch, 3 off).</summary>
    public int HurtDisplayMode;
    /// <summary>Active shake table kind (0 inactive, 1 light, 2 heavy).</summary>
    public byte HurtTableKind;
    /// <summary>Current 0..15 index into the active hurt shake table.</summary>
    public int HurtFlashStep;
    /// <summary>Whether a single-frame red cross-hatch overlay is queued for this frame.</summary>
    public bool PendingCrossHatch;
    /// <summary>Active slanted-roll view shake offset.</summary>
    public short ViewBobOffset;
    /// <summary>Last observed player motor hurt flash tick count.</summary>
    public int LastMotorHurtTicks;
    /// <summary>Last observed player motor hurt event serial.</summary>
    public int LastMotorHurtSerial;
    /// <summary>Whether hurt progression already stepped during the current weather tick.</summary>
    public bool HurtSteppedThisWeatherTick;
}
