namespace ArenaRE;

/// <summary>Level map locks, step-on triggers, teleport targets, lights, automap notes, and creature-opened doors.</summary>
public class VoxelGridAnnotations
{
    private readonly Dictionary<Vec2i, int> locks = [];
    private readonly List<MifTrigger> triggers = [];
    private readonly HashSet<Vec2i> firedTriggers = [];
    private readonly List<MifLight> staticLights = [];
    private readonly Dictionary<Vec2i, string> automapNotes = [];
    private readonly List<Vec2i> pendingCreatureOpenedDoors = [];
    private IReadOnlyList<Vec2i> targets = [];
    private byte[] textPayload = [];

    /// <summary>Gets active map locks keyed by tile coordinate.</summary>
    public Dictionary<Vec2i, int> Locks => locks;
    /// <summary>Gets active step-on floor triggers.</summary>
    public List<MifTrigger> Triggers => triggers;
    /// <summary>Gets triggered coordinates already fired once.</summary>
    public HashSet<Vec2i> FiredTriggers => firedTriggers;
    /// <summary>Gets teleport target coordinates from TARG.</summary>
    public IReadOnlyList<Vec2i> Targets => targets;
    /// <summary>Gets static point lights from LITE and @FLATS.</summary>
    public List<MifLight> StaticLights => staticLights;
    /// <summary>Gets custom automap notes keyed by tile coordinate.</summary>
    public Dictionary<Vec2i, string> AutomapNotes => automapNotes;
    /// <summary>Gets a writable reference to raw MIF TEXT chunk payload bytes.</summary>
    public ref byte[] TextPayload => ref textPayload;

    /// <summary>Clears all locks, triggers, targets, lights, notes, text payload, and pending doors.</summary>
    public void Reset()
    {
        locks.Clear();
        triggers.Clear();
        firedTriggers.Clear();
        targets = [];
        staticLights.Clear();
        automapNotes.Clear();
        pendingCreatureOpenedDoors.Clear();
        textPayload = [];
    }

    /// <summary>Populates locks, triggers, targets, and lights loaded from a level file.</summary>
    public void SetAnnotations(
        IReadOnlyList<MifLock> mifLocks,
        IReadOnlyList<MifTrigger> mifTriggers,
        IReadOnlyList<Vec2i> mifTargets,
        IReadOnlyList<MifLight> lights)
    {
        locks.Clear();

        for (var i = 0; i < mifLocks.Count; i++)
            locks[new(mifLocks[i].X, mifLocks[i].Y)] = mifLocks[i].LockLevel;

        triggers.Clear();
        triggers.AddRange(mifTriggers);
        targets = mifTargets;
        staticLights.Clear();
        staticLights.AddRange(lights);
    }

    /// <summary>Records a door tile opened automatically by a creature during collision sampling.</summary>
    public void AddCreatureOpenedDoor(Vec2i doorTile) => pendingCreatureOpenedDoors.Add(doorTile);

    /// <summary>Drains door tiles opened by creatures so door simulation steps and auto-closes them.</summary>
    public void DrainCreatureOpenedDoors(List<Vec2i> destination)
    {
        if (pendingCreatureOpenedDoors.Count == 0)
            return;

        destination.AddRange(pendingCreatureOpenedDoors);
        pendingCreatureOpenedDoors.Clear();
    }
}
