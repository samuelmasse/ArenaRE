namespace ArenaRE;

/// <summary>Spellmaker purchase confirmation and validation messages unpacked from the executable.</summary>
public readonly record struct SpellmakerMessages(
    string Inscribed,
    string NoGold,
    string NoRoom,
    string NeedName,
    string NeedEffect);
