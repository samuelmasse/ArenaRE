namespace ArenaRE;

/// <summary>Complete structured representation of the 0x0DE7-byte DOS SAVEGAME engine level-state block.</summary>
public readonly record struct DosSaveEngineLevelData(
    byte WeatherType,
    byte CurrentFloor,
    string InfName,
    DosSaveEnginePose Pose,
    List<MifLock> Locks,
    List<MifTrigger> Triggers,
    DosSaveEngineViewData View)
{
    /// <summary>Creates engine level state data using default movement/lighting limits and empty extended lists.</summary>
    public DosSaveEngineLevelData(
        byte weatherType,
        byte currentFloor,
        string infName,
        DosSaveEnginePose pose,
        List<MifLock> locks,
        List<MifTrigger> triggers)
        : this(weatherType, currentFloor, infName, pose, locks, triggers, DosSaveEngineViewData.Default) { }
}
