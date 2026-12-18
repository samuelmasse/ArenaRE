namespace ArenaRE;

/// <summary>Preallocated humanoid outfit plan caches and townsfolk palette-remap scratch workspaces.</summary>
public struct LevelRenderSpriteCacheState
{
    /// <summary>Reusable list of resolved outfit layers for the current humanoid actor.</summary>
    public List<LevelOutfitLayerDraw> OutfitLayersScratch;
    /// <summary>Reusable 256-byte townsfolk clothing and skin palette remap table.</summary>
    public byte[] PersonRemapScratch;
    /// <summary>Reusable remapped townsfolk pixel workspace grown as needed.</summary>
    public byte[] RemappedSpriteScratch;
    /// <summary>Cached default outfit plans for the 18 humanoid NPC classes.</summary>
    public LevelOutfitSpritePlan?[] NpcClassPlans;
    /// <summary>Cached dynamic humanoid outfit plans keyed by equipment and sex bitfield.</summary>
    public Dictionary<uint, LevelOutfitSpritePlan> DynamicHumanoidPlans;
    /// <summary>Cached outfit plans for the 3 city guard ranks.</summary>
    public LevelOutfitSpritePlan?[] GuardPlans;
}
