namespace ArenaRE;

/// <summary>Mages Guild purchasable standard spell option.</summary>
/// <param name="SpellId">0..46 standard spell ID in <see cref="WorldSessionArchive.StandardSpells"/>.</param>
/// <param name="Spell">Underlying spell definition.</param>
/// <param name="BasePrice">Pre-holiday purchase price.</param>
/// <param name="Price">Holiday-scaled purchase price.</param>
/// <param name="AlreadyKnown">Whether <paramref name="SpellId"/> is already in <see cref="PlayerPack.KnownSpellIds"/>.</param>
public readonly record struct GuildSpellOption(
    int SpellId,
    SpellDefinition Spell,
    ushort BasePrice,
    uint Price,
    bool AlreadyKnown);
