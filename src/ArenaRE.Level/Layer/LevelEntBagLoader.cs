namespace ArenaRE;

/// <summary>Registers all level ECS Ent bags on <see cref="LevelEntIdxContext"/> before any Ent allocation.</summary>
[LevelLoader]
public class LevelEntBagLoader(
    LevelEntIdxContext context,
    LevelFlatBag flatBag,
    LevelActorBag actorBag,
    LevelProjectileBag projectileBag,
    LevelLootBag lootBag,
    LevelEffectBag effectBag)
{
    /// <summary>Registers every level ECS bag on the indexed context.</summary>
    public void Run()
    {
        context.AddBag(flatBag);
        context.AddBag(actorBag);
        context.AddBag(projectileBag);
        context.AddBag(lootBag);
        context.AddBag(effectBag);
    }
}
