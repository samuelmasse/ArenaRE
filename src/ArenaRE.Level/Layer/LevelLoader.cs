namespace ArenaRE;

/// <summary>Initializes <see cref="LevelScope"/> by registering ECS bags and indexes before loading the level.</summary>
[LevelLoader]
public class LevelLoader(LevelEntLoader entLoader, MifLevelLoader mifLoader)
{
    /// <summary>Registers all ECS indexed bags and loads the target level.</summary>
    public void Run()
    {
        entLoader.Run();
        mifLoader.Load();
    }
}
