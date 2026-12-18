namespace ArenaRE;

/// <summary>Static potion definition.</summary>
/// <param name="Id">0-based potion type ID (0..14).</param>
/// <param name="Name">Potion display name.</param>
/// <param name="SpellId">Invoked spell ID (255 = Restore Power).</param>
/// <param name="BasePrice">Base gold price.</param>
public readonly record struct PotionDef(int Id, string Name, int SpellId, int BasePrice);
