namespace ArenaRE;

/// <summary>Complete player record decoded from or encoded into a DOS game-state save block.</summary>
public readonly record struct DosSavePlayerData(
    DosSavePlayerIdentity Identity,
    DosSavePlayerVitals Vitals,
    DosSavePlayerModifiers Modifiers,
    DosSavePlayerModifiersExtra ModifiersExtra,
    DosSavePlayerTiers Tiers,
    DosSavePlayerResources Resources);
