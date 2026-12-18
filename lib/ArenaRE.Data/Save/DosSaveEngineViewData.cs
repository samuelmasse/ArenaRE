namespace ArenaRE;

/// <summary>Extended level metadata, MIF header, limits, static lights, and target spots inside DOS SAVEGAME engine state.</summary>
public readonly record struct DosSaveEngineViewData(
    string LevelName,
    string LevelFile,
    byte[] MifHeader,
    DosSaveEngineLimits Limits,
    List<MifLight> LevelLights,
    List<Vec2i> Targets)
{
    /// <summary>Exact byte length of the embedded MIF header slice at EngineState+0x83A..0x84E (21 bytes).</summary>
    public const int MifHeaderBytes = 21;

    /// <summary>Default empty extended engine state with classic movement and lighting limits.</summary>
    public static DosSaveEngineViewData Default => new(
        string.Empty,
        string.Empty,
        [],
        DosSaveEngineLimits.Default,
        [],
        []);
}
