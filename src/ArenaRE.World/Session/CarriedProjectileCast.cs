namespace ArenaRE;

/// <summary>Spell cast snapshot carried by a lingering in-flight projectile across a classic building exit.</summary>
public readonly record struct CarriedProjectileCast(
    SpellDefinition Spell,
    int SpellId,
    bool IsPlayerCaster,
    int CasterLevel,
    ushort Flags);
