namespace ArenaRE;

/// <summary>Registers all maintained ECS component indexes on <see cref="LevelEntIdxContext"/>.</summary>
[LevelLoader]
public class LevelEntIndexLoader(
    LevelEntIdxContext context,
    LevelActorSlotIndex actorSlots,
    LevelProjectileSlotIndex projectileSlots,
    LevelActorMagicIndex actorMagicIndex,
    LevelLootIndex lootIndex)
{
    /// <summary>Registers every maintained level ECS index on the indexed context.</summary>
    public void Run()
    {
        context.AddIndex(actorSlots.Remove)
            .OnChange<int, LevelActorComponents.ActorSlot>(actorSlots.Update);
        context.AddIndex(projectileSlots.Remove)
            .OnChange<int, LevelProjectileComponents.ProjectileSlot>(projectileSlots.Update);
        context.AddIndex(actorMagicIndex.Remove)
            .OnChange<ushort, LevelActorComponents.MagicRecordId>(actorMagicIndex.Update);
        context.AddIndex(lootIndex.Remove)
            .OnChange<int, LevelLootComponents.LootBagIndex>(lootIndex.OnIndexChanged)
            .OnChange<bool, LevelComponents.IsLootPile>(lootIndex.OnMarkerChanged);
    }
}
