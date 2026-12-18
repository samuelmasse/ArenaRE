namespace ArenaRE;

/// <summary>Complete Spellmaker effect specifications, visual form templates, and text strings.</summary>
public readonly record struct SpellmakerCatalog(
    SpellmakerEffectSpec[] Effects,
    SpellmakerFormTemplate[] Forms,
    string[] SubKindList3,
    string[] SubKindList8,
    string[] SpecialAKindList,
    SpellmakerStrings Strings);
