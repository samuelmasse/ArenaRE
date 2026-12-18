namespace ArenaRE;

/// <summary>Registers all level ECS bags and maintained indexes on <see cref="LevelEntIdxContext"/> before any Ent allocation.</summary>
[LevelLoader]
public class LevelEntLoader(LevelEntBagLoader bagLoader, LevelEntIndexLoader indexLoader)
{
    /// <summary>Registers every level ECS bag and maintained index on the indexed context.</summary>
    public void Run()
    {
        bagLoader.Run();
        indexLoader.Run();
    }
}
