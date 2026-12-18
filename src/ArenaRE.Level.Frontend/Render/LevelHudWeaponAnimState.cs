namespace ArenaRE;

/// <summary>First-person weapon draw, sheathe, and bow reload animation state.</summary>
public struct LevelHudWeaponAnimState
{
    public bool Initialized;
    public bool PrevWeaponDrawn;
    public bool HasClockMotion;
    public bool HoldFirstFrame;
    public ulong LastPitTicks;
    public int WeaponFrame;
    public int BowReloadTicks;
}
