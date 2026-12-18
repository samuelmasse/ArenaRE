namespace ArenaRE;

/// <summary>Indexed ECS arena owning all live flats, actors, projectiles, and loot piles in <see cref="LevelScope"/>.</summary>
[Level]
public class LevelEntArena(LevelEntIdxContext context) : EntIdxArena(context)
{
    /// <summary>Releases all Ents and disposes the indexed context.</summary>
    public override void Dispose()
    {
        base.Dispose();
        context.Dispose();
    }
}
