namespace ArenaRE;

/// <summary>Spell target delivery mode (0..4).</summary>
public enum SpellmakerTargetType : byte
{
    /// <summary>Affects only the caster.</summary>
    Self = 0,

    /// <summary>Affects a single target at touch range.</summary>
    Touch = 1,

    /// <summary>Affects a single target at range.</summary>
    RangedSingle = 2,

    /// <summary>Affects an area centered around the caster.</summary>
    AreaAroundCaster = 3,

    /// <summary>Affects an area centered at a ranged impact point.</summary>
    RangedArea = 4,
}
