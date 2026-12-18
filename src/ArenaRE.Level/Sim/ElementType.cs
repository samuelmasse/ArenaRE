namespace ArenaRE;

/// <summary>Five elemental damage and resistance channels.</summary>
public enum ElementType : ushort
{
    /// <summary>Fire element (index 0).</summary>
    Fire = 0,
    /// <summary>Cold / Frost element (index 1).</summary>
    Cold = 1,
    /// <summary>Poison element (index 2).</summary>
    Poison = 2,
    /// <summary>Shock / Lightning element (index 3).</summary>
    Shock = 3,
    /// <summary>Raw Magic element (index 4).</summary>
    Magic = 4,
}
