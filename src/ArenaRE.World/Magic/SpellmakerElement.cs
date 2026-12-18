namespace ArenaRE;

/// <summary>Spell elemental school (0..5).</summary>
public enum SpellmakerElement : byte
{
    /// <summary>Fire element.</summary>
    Fire = 0,

    /// <summary>Cold / Frost element.</summary>
    Cold = 1,

    /// <summary>Shock / Electricity element.</summary>
    Shock = 2,

    /// <summary>Poison / Acid element.</summary>
    Poison = 3,

    /// <summary>Pure Magic element.</summary>
    Magic = 4,

    /// <summary>No element required (selected automatically when no active effect takes an element).</summary>
    None = 5,
}
