namespace ArenaRE;

/// <summary>Loot pile and corpse container ECS components in <see cref="LevelEntArena"/>.</summary>
[Components]
public interface ILevelLootComponents
{
    int GoldAmount { get; set; }
    int LootBagIndex { get; set; }
    LootPileData LootPile { get; set; }
}
