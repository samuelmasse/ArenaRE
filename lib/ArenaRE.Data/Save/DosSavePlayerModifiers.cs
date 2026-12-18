namespace ArenaRE;

/// <summary>Primary derived player attribute modifiers stored inside a DOS game-state block.</summary>
public readonly record struct DosSavePlayerModifiers(
    short DamageMod,
    ushort MaxWeight,
    short IntMod,
    short MagicDef,
    ushort WilModHalf,
    short DefenceMod,
    short AttackMod,
    short AgilityMod);
