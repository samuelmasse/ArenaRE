namespace ArenaRE;

/// <summary>Compass toggle, portrait recovery lock, and explicit weapon frame override state.</summary>
public struct LevelHudDisplayState
{
    public bool CompassVisible;
    public HudPortraitStatus? LastDrawnPortraitStatus;
    public bool FreezePortraitRecovery;
    public int? ExplicitDosWeaponFrame;
    public int? ExplicitDosWeaponType;
}
