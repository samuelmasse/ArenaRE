namespace ArenaRE;

/// <summary>Core shared spatial, visual, and bag-marker ECS components for all Ents in <see cref="LevelEntArena"/>.</summary>
[Components]
public interface ILevelComponents
{
    [ComponentToString] LevelEntKind Kind { get; set; }
    Vec3i Position { get; set; }
    Vec3i Velocity { get; set; }
    int Heading { get; set; }
    int FlatIndex { get; set; }
    int AnimFrame { get; set; }
    int AnimTimer { get; set; }
    int TimerTicks { get; set; }
    int LightRadius { get; set; }
    LevelEntFlags Flags { get; set; }
    bool IsFlat { get; set; }
    bool IsActor { get; set; }
    bool IsProjectile { get; set; }
    bool IsLootPile { get; set; }
    bool IsEffectFlat { get; set; }
}
