namespace ArenaRE;

/// <summary>Mages Guild purchasable potion option (indices 0..14).</summary>
/// <param name="PotionKind">0..14 potion type index.</param>
/// <param name="Name">Unpacked potion display name.</param>
/// <param name="BasePrice">Pre-holiday unit gold price.</param>
/// <param name="UnitPrice">Holiday-scaled unit gold price.</param>
/// <param name="SpellId">Underlying standard spell ID invoked when drunk.</param>
public readonly record struct GuildPotionOption(
    byte PotionKind,
    string Name,
    ushort BasePrice,
    uint UnitPrice,
    byte SpellId);
