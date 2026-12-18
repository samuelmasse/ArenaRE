namespace ArenaRE;

/// <summary>Active lunar phase day cache and orbital state for Masser and Secunda.</summary>
public struct LevelSkyMoonState
{
    /// <summary>Last unpacked lunar phase day (0xFF when unloaded).</summary>
    public byte MoonPhaseDay;
    /// <summary>Primary moon (Masser) render state.</summary>
    public LevelSkyMoonBody Moon1;
    /// <summary>Secondary moon (Secunda) render state.</summary>
    public LevelSkyMoonBody Moon2;
}
