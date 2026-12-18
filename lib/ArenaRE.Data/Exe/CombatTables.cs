namespace ArenaRE;

/// <summary>Static combat, weapon swing, shield coverage, guard, and creature tables extracted from ACD.EXE.</summary>
public readonly record struct CombatTables
{
    public required byte[] HitLocationTable { get; init; }
    public required byte[][] ShieldCoverageMasks { get; init; }
    public required byte[] MaterialWearRates { get; init; }
    public required byte[] SlayableCreatureIds { get; init; }
    public required byte[] MaterialNeededTable { get; init; }
    public required byte[] FistDamageTable { get; init; }
    public required byte[] BloodFlatTable { get; init; }
    public required byte[] CreatureFlyerTable { get; init; }
    public required byte[] CreatureAuraOrSpecialTable { get; init; }
    public required ushort[] MonsterSpellFlags { get; init; }
    public required byte[] SwingFramesWeapon { get; init; }
    public required byte[] SwingFramesHands { get; init; }
    public required byte[] GuardRankStats { get; init; }
    public required byte[] GuardArmor { get; init; }
    public required byte[] GuardShields { get; init; }
    public required byte[] GuardBaseLevels { get; init; }
    public required byte[] GuardRankChances { get; init; }
    public required byte[] MissileWeaponTypes { get; init; }
    public required byte[] MonsterSoundIds { get; init; }
    public required byte[] MonsterTableF83 { get; init; }
    public required ushort[] MonsterScaleTable { get; init; }
    public required byte[] MonsterLevels { get; init; }
    public required ushort[] MonsterHpRanges { get; init; }
    public required uint[] MonsterBaseXp { get; init; }
    public required byte[] MonsterXpPerHp { get; init; }
    public required byte[] MonsterDamageRanges { get; init; }
    public required byte[] MonsterSpecialKind { get; init; }
    public required byte[] MonsterSpecialData { get; init; }
    public required byte[] MonsterType2aData { get; init; }
    public required byte[] MonsterClasses { get; init; }
    public required byte[] MonsterPortraits { get; init; }
    public required string[] MonsterGraphicNames { get; init; }
    public required byte[] MonsterAttrs { get; init; }
}
