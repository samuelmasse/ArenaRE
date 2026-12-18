namespace ArenaRE;

/// <summary>Static shop level, magic trinket generation, and tavern inn room tables extracted from ACD.EXE.</summary>
public readonly record struct ShopTables
{
    public required byte[] ShopLevelSteps { get; init; }
    public required byte[] ShopLevelRangesCity0 { get; init; }
    public required byte[] ShopLevelRangesCity1 { get; init; }
    public required byte[] ShopLevelRangesOther { get; init; }
    public required byte[] TrinketSubKindSteps { get; init; }
    public required byte[] TrinketSubKindMinLevels { get; init; }
    public required ushort[] TrinketBasePrices { get; init; }
    public required byte[] TrinketValueRanges { get; init; }
    public required byte[] TrinketVar0Spells { get; init; }
    public required byte[] TrinketVar0MinLevels { get; init; }
    public required ushort[] TrinketVar0UnitPrices { get; init; }
    public required byte[] TrinketVar1Spells { get; init; }
    public required byte[] TrinketVar1MinLevels { get; init; }
    public required ushort[] TrinketVar1UnitPrices { get; init; }
    public required byte[] TrinketVar2Spells { get; init; }
    public required byte[] TrinketVar2MinLevels { get; init; }
    public required ushort[] TrinketVar2UnitPrices { get; init; }
    public required byte[] Kind1SubKindSteps { get; init; }
    public required byte[] Kind1SubKindMinLevels { get; init; }
    public required ushort[] Kind1SubKindPrices { get; init; }
    public required byte[] Kind1MinLevels { get; init; }
    public required ushort[] Kind1TypePrices { get; init; }
    public required byte[] Kind1Spells { get; init; }
    public required byte[] Kind2GradeSteps { get; init; }
    public required ushort[] Kind2GradePrices { get; init; }
    public required string[] InnRoomNames { get; init; }
    public required ushort[] InnRoomPrices { get; init; }
}
