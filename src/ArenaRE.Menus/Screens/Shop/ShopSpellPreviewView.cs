namespace ArenaRE;

/// <summary>Immutable view data for Mages Guild standard spell inspection prior to haggling (<c>BUYSPELL.IMG</c>).</summary>
/// <param name="SpellName">Standard spell name.</param>
/// <param name="ElementName">Formatted element name.</param>
/// <param name="TargetName">Formatted target mode name.</param>
/// <param name="CastingSpCost">Casting SP cost at the player's current level.</param>
/// <param name="GoldPrice">Holiday-scaled guild asking price in gold.</param>
/// <param name="DescriptionLines">Formatted <c>SPELLMKR.TXT</c> effect description lines.</param>
/// <param name="AlreadyKnown">Whether the player already knows this spell.</param>
public readonly record struct ShopSpellPreviewView(
    string SpellName,
    string ElementName,
    string TargetName,
    ushort CastingSpCost,
    uint GoldPrice,
    IReadOnlyList<string> DescriptionLines,
    bool AlreadyKnown);
