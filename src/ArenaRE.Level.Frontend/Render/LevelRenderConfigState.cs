namespace ArenaRE;

/// <summary>Shared level-scoped renderer options, callbacks, and humanoid/townsfolk sprite remap caches.</summary>
[Level]
public class LevelRenderConfigState
{
    /// <summary>Mutable detail slider reach, animation flags, and gameplay callbacks.</summary>
    public LevelRenderOptionsState Options;
    /// <summary>Preallocated outfit plan caches and townsfolk palette-remap buffers.</summary>
    public LevelRenderSpriteCacheState SpriteCache;
    /// <summary>Whether live non-dead creature actors are suppressed from rendering (active while resting).</summary>
    public bool SuppressLiveCreatures;
    /// <summary>Whether outdoor twilight/daylight stepping is deferred until after 3D rendering.</summary>
    public bool DeferOutdoorLightToPostRender;

    /// <summary>Initializes default detail settings and preallocated sprite remap buffers.</summary>
    public LevelRenderConfigState()
    {
        Options = new()
        {
            DetailRings = LevelRenderConstants.DefaultDetailRings,
            PendingDetailRings = LevelRenderConstants.DefaultDetailRings,
            SpriteHeightScale = LevelRenderConstants.DefaultActorHeightScale,
            DosFrameCounter = -1,
        };
        SpriteCache = new()
        {
            OutfitLayersScratch = [],
            PersonRemapScratch = new byte[256],
            RemappedSpriteScratch = new byte[16384],
            NpcClassPlans = new LevelOutfitSpritePlan?[18],
            DynamicHumanoidPlans = [],
            GuardPlans = new LevelOutfitSpritePlan?[3],
        };
    }
}
