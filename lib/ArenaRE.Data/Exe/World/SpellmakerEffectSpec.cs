namespace ArenaRE;

/// <summary>Per-effect Spellmaker kind names, description IDs, cost factors, target bounds, and form dispatch.</summary>
public readonly record struct SpellmakerEffectSpec(
    SpellmakerKindListKind KindListKind,
    string[] KindNames,
    ushort[] DescIdsByKind,
    Vec3u16[] CostFactorsByKind,
    ushort LowestTargetDirect,
    ushort[] LowestTargetByAltByte,
    byte FormByteDirect,
    byte[] FormBytesByKind);
