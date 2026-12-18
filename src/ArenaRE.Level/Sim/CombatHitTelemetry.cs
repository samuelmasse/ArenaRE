namespace ArenaRE;

/// <summary>Most recent combat hit roll and active weapon swing telemetry.</summary>
public struct CombatHitTelemetry
{
    /// <summary>Most recently rolled hit location (<c>0..6</c>).</summary>
    public int LastHitLocation;

    /// <summary>Most recently evaluated final to-hit chance.</summary>
    public ushort LastHitChance;

    /// <summary>Cached weapon animation and damage class (<c>0..9</c>).</summary>
    public byte ActiveWeaponClass;

    /// <summary>Starting weapon animation frame selected for the active 16-sector swing.</summary>
    public byte CurrentSwingStartFrame;
}
