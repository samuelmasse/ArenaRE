namespace ArenaRE;

/// <summary>Single decoded floor inside a .MIF file.</summary>
public readonly record struct MifLevel(
    string Name,
    string InfoFileName,
    ushort[] Floor,
    ushort[] Walls,
    ushort[] Ceiling,
    IReadOnlyList<MifLock> Locks,
    IReadOnlyList<MifTrigger> Triggers,
    IReadOnlyList<Vec2i> Targets,
    IReadOnlyList<MifLight> Lights,
    byte[] TextPayload,
    int NumFloors,
    byte[] LastLzhufTreeTail)
{
    /// <summary>Initializes a decoded floor without trailing decompression tree metadata.</summary>
    public MifLevel(
        string Name,
        string InfoFileName,
        ushort[] Floor,
        ushort[] Walls,
        ushort[] Ceiling,
        IReadOnlyList<MifLock> Locks,
        IReadOnlyList<MifTrigger> Triggers,
        IReadOnlyList<Vec2i> Targets,
        IReadOnlyList<MifLight> Lights,
        byte[] TextPayload,
        int NumFloors)
        : this(Name, InfoFileName, Floor, Walls, Ceiling, Locks, Triggers, Targets, Lights, TextPayload, NumFloors, [])
    {
    }
    /// <summary>Gets the byte length of the raw TEXT chunk payload.</summary>
    public int TextBytes => TextPayload.Length;
    /// <summary>Gets the number of locks declared in this floor.</summary>
    public int LockCount => Locks.Count;
    /// <summary>Gets the number of floor triggers declared in this floor.</summary>
    public int TriggerCount => Triggers.Count;
    /// <summary>Gets the number of target/spawn coordinates declared in this floor.</summary>
    public int TargetCount => Targets.Count;
    /// <summary>Gets the number of static lights declared in this floor.</summary>
    public int LightCount => Lights.Count;
}
