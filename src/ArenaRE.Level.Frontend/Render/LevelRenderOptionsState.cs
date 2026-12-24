namespace ArenaRE;

/// <summary>Mutable renderer configuration options and gameplay integration callbacks.</summary>
public struct LevelRenderOptionsState
{
    /// <summary>Active concentric-ring visibility reach used by 3D rendering, clamped to 6..26.</summary>
    public int DetailRings;
    /// <summary>Pending concentric-ring reach written by the Options slider and committed at end of tick.</summary>
    public int PendingDetailRings;
    /// <summary>0.8 fixed-point vertical height scale applied to actor sprites.</summary>
    public int SpriteHeightScale;
    /// <summary>Whether one-shot effect flat animations advance immediately during rendering.</summary>
    public bool StepEffectFlatsOnDraw;
    /// <summary>Whether view shake presentation is deferred to the caller after HUD overlays.</summary>
    public bool DeferViewShakeToPresent;
    /// <summary>Whether the outdoor scrolling fog screen pass is deferred until after post-render physics.</summary>
    public bool DeferFogOverlayToPostPhysics;
    /// <summary>Optional external frame counter pacing animated map flats (-1 uses clock PIT ticks).</summary>
    public int DosFrameCounter;
    /// <summary>Optional callback resolving a humanoid actor's live fight class, weapon, armor, shield, and sex.</summary>
    public Func<
        EntMutIdx,
        (bool Found, int ClassIdx, byte WeaponType, byte ArmorQuality, byte ShieldType, bool IsFemale, bool HasDrawnWeaponLayer)>?
        ResolveHumanoidOutfit;
    /// <summary>Optional callback activating marked creature spawn flats discovered during ring traversal.</summary>
    public Func<int, int, byte, int, bool>? OnActivateFlatCreature;
}
