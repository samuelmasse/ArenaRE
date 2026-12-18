namespace ArenaRE;

/// <summary>Core class identification, hit die, spell-point scaling, and base XP for a humanoid enemy class.</summary>
public readonly record struct HumanoidClassIdentity(
    int CreatureTypeId,
    int ClassIndex,
    byte ClassByte,
    string Name,
    int HitDie,
    byte SpellPointsKind,
    ushort BaseXp);
