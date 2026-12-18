namespace ArenaRE;

/// <summary>Target selection mode for a pending player spell cast.</summary>
public enum MagicCastTargetKind : byte
{
    /// <summary>Touch-range target selection.</summary>
    Touch = 0,

    /// <summary>Aimed projectile or directional spell target selection.</summary>
    Aimed = 1,

    /// <summary>Area-around-caster detonation.</summary>
    Area = 0xFF,
}
