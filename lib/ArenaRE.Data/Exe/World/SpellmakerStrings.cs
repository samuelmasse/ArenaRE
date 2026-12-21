namespace ArenaRE;

/// <summary>Grouped Spellmaker description templates, validation messages, and Effects action menu.</summary>
public readonly record struct SpellmakerStrings(
    SpellmakerDescStrings Desc,
    SpellmakerMessages Messages,
    ShopMenuOptions EffectsMenu);
