namespace ArenaRE;

/// <summary>Movement speeds, view/light reach, and player personal light radius stored in DOS SAVEGAME engine state.</summary>
public readonly record struct DosSaveEngineLimits(
    ushort DefaultWalkSpeed,
    ushort TurnSpeed,
    ushort DrawReach,
    ushort LightReach,
    ushort PlayerLightRadius)
{
    /// <summary>Default classic engine speed and lighting limits matching ACD.EXE v1.07.</summary>
    public static DosSaveEngineLimits Default => new(29, 17, 10, 0x0800, 0x0140);
}
