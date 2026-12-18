namespace ArenaRE;

/// <summary>Static magic, spellmaker, elemental missile, potion, and disease tables extracted from ACD.EXE.</summary>
public readonly record struct MagicTables
{
    public const int SpellmakerEffectCount = 25;

    public required byte[] SpellmakerCompatMatrix { get; init; }
    public required byte[] ClassSpellCostFactors { get; init; }
    public required byte[] HealerSpellCostFactors { get; init; }
    public required byte[] MageSpellCostFactors { get; init; }
    public required byte[] NightbladeSpellCostFactors { get; init; }
    public required byte[] ElementMissileFlats { get; init; }
    public required string[] ElementHandNames { get; init; }
    public required byte[] PotionSpellIds { get; init; }
    public required byte[] DiseaseCarrierTypes { get; init; }
    public required byte[][] DiseaseLists { get; init; }
    public required byte[] DiseaseRanges { get; init; }
    public required byte[] TimedDiseaseIds { get; init; }
    public required byte[][] DiseaseFieldLists { get; init; }
    public required byte[] EffectTakesElement { get; init; }
    public required byte[] EffectBits { get; init; }
    public required short[] AreaSpellOffsets { get; init; }
    public required string[] SpellmakerEffectNames { get; init; }
    public required string[] SpellmakerElementNames { get; init; }
    public required string[] SpellmakerTargetNames { get; init; }
    public required byte[] SpellmakerEffectFormTable { get; init; }
    public required ushort[] SpellmakerCostFactorPool { get; init; }
    public required string EffectYouAreFormat { get; init; }
    public required string EffectIsFormat { get; init; }
    public required string[] EffectMessageNames { get; init; }
}
