namespace ArenaRE;

/// <summary>Static item, weapon, armor, material, accessory, artifact, and lockpick tables extracted from ACD.EXE.</summary>
public readonly record struct ItemTables
{
    public required string[] KeyNames { get; init; }
    public required byte[] ConditionSteps { get; init; }
    public required string[] ConditionNames { get; init; }
    public required string[] AccessoryNames { get; init; }
    public required string[] RingAccessoryNames { get; init; }
    public required string[] BraceletAccessoryNames { get; init; }
    public required byte[] AccessoryCastLevels { get; init; }
    public required byte[] RingBonusTable { get; init; }
    public required byte[] ArtifactAccessoryRatings { get; init; }
    public required byte[] MagicBaseTypes { get; init; }
    public required byte[] ArtifactMaterials { get; init; }
    public required string[] ArtifactNames { get; init; }
    public required byte[] ArtifactBonusTable { get; init; }
    public required byte[] QuestPieceTable { get; init; }
    public required byte[] ClassLockpickDivisors { get; init; }
    public required string[] WeaponNames { get; init; }
    public required byte[] WeaponHands { get; init; }
    public required ushort[] WeaponConditions { get; init; }
    public required byte[] WeaponPrices { get; init; }
    public required byte[] WeaponMinLevels { get; init; }
    public required byte[] QualitySteps { get; init; }
    public required byte[] WeaponDamages { get; init; }
    public required string[] WeaponSuffixes { get; init; }
    public required byte[] WeaponEnchantSpells { get; init; }
    public required byte[] WeaponEnchantMinLevels { get; init; }
    public required ushort[] WeaponEnchantPrices { get; init; }
    public required string[][] ArmorNameLists { get; init; }
    public required string[] ArmorPartNames { get; init; }
    public required string[] ArmorBodyPartNames { get; init; }
    public required byte[] ArmorLeatherPrices { get; init; }
    public required byte[] ArmorChainPrices { get; init; }
    public required byte[] ArmorPlatePrices { get; init; }
    public required ushort[] ArmorLeatherConditions { get; init; }
    public required ushort[] ArmorChainConditions { get; init; }
    public required ushort[] ArmorPlateConditions { get; init; }
    public required byte[] ArmorMagicMinLevels { get; init; }
    public required byte[] ArmorPlateMinLevels { get; init; }
    public required byte[] ArmorChainMinLevels { get; init; }
    public required byte[] ArmorLeatherMinLevels { get; init; }
    public required string[] ArmorSuffixes { get; init; }
    public required byte[] ArmorEnchantSpells { get; init; }
    public required byte[] ArmorEnchantMinLevels { get; init; }
    public required ushort[] ArmorEnchantPrices { get; init; }
    public required string[] MaterialNames { get; init; }
    public required sbyte[] MaterialBonuses { get; init; }
    public required byte[] MaterialSteps { get; init; }
    public required ushort[] MaterialPrices { get; init; }
    public required byte[] ShieldRatings { get; init; }
    public required string[] PotionNames { get; init; }
    public required ushort[] PotionPrices { get; init; }
    public required string[] AttributeNames { get; init; }
    public required string[] AttributeSuffixes { get; init; }
    public required string[] RingSuffixes0 { get; init; }
    public required string[] RingSuffixes1 { get; init; }
    public required string[] RingSuffixes2 { get; init; }
}
