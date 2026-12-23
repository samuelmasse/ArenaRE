namespace ArenaRE;

/// <summary>Groups the active level's ECS arena, loot registry, loot bag, actor bag, and static flat bag.</summary>
[Level]
public class LevelPlayLootHub(
    LevelEntArena arena,
    LevelLootRegistry lootRegistry,
    LevelLootBag lootBag,
    LevelActorBag actorBag,
    LevelFlatBag flatBag)
{
    /// <summary>Gets the ECS entity arena.</summary>
    public LevelEntArena Arena => arena;

    /// <summary>Gets the floor loot and corpse pile registry.</summary>
    public LevelLootRegistry LootRegistry => lootRegistry;

    /// <summary>Gets the ECS bag of active loot pile entities.</summary>
    public LevelLootBag LootBag => lootBag;

    /// <summary>Gets the ECS bag of active creature and townsfolk entities.</summary>
    public LevelActorBag ActorBag => actorBag;

    /// <summary>Gets the ECS bag of active static and effect flat entities.</summary>
    public LevelFlatBag FlatBag => flatBag;
}
