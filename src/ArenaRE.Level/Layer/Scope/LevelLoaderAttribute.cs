namespace ArenaRE;

/// <summary>Marks transient loader and unloader services for <see cref="LevelScope"/>.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public class LevelLoaderAttribute : InjectorAttribute;
