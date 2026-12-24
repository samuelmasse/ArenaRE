namespace ArenaRE;

/// <summary>Persistent cross-level player vertical physics and bob-cycle carryover state.</summary>
public class WorldMotorCarryover
{
    /// <summary>Initial vertical gravity velocity in world units per tick (4).</summary>
    public const int InitialFallSpeed = 4;

    private int waterBobStep;
    private int levBobStep;
    private int fallSpeed = InitialFallSpeed;
    private bool levitateActive;
    private int lastStepX;
    private int lastStepY;
    private string? hudMessage;
    private int hudMessageTicks;

    /// <summary>Gets a reference to the persistent 0..15 water-bob cycle index.</summary>
    public ref int WaterBobStep => ref waterBobStep;
    /// <summary>Gets a reference to the persistent 0..7 levitation vertical bob index.</summary>
    public ref int LevBobStep => ref levBobStep;
    /// <summary>Gets a reference to the persistent exponential vertical fall speed.</summary>
    public ref int FallSpeed => ref fallSpeed;
    /// <summary>Gets a reference to whether levitation vertical bobbing carried over across area loads.</summary>
    public ref bool LevitateActive => ref levitateActive;
    /// <summary>Gets a reference to the persistent last footstep world X anchor.</summary>
    public ref int LastStepX => ref lastStepX;
    /// <summary>Gets a reference to the persistent last footstep world Y anchor.</summary>
    public ref int LastStepY => ref lastStepY;

    /// <summary>Gets or sets the top-banner HUD message carried over across area loads.</summary>
    public string? HudMessage
    {
        get => hudMessage;
        set => hudMessage = value;
    }

    /// <summary>Gets or sets remaining ticks for <see cref="HudMessage"/>.</summary>
    public int HudMessageTicks
    {
        get => hudMessageTicks;
        set => hudMessageTicks = value;
    }

    /// <summary>Clears any carried-over HUD top-banner message.</summary>
    public void ClearHudMessage()
    {
        hudMessage = null;
        hudMessageTicks = 0;
    }
}
