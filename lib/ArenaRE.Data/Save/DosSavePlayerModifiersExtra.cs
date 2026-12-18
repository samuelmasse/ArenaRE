namespace ArenaRE;

/// <summary>Secondary derived player attribute modifiers stored inside a DOS game-state block.</summary>
public readonly record struct DosSavePlayerModifiersExtra(
    short SpeedMod,
    short HpMod,
    ushort EnduranceX2,
    short HealMod,
    short PersonalityMod,
    ushort LuckMod,
    byte AttrSumWilEnd,
    byte AttrSumStrInt);
