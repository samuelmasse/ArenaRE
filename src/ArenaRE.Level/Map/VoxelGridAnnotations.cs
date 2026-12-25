namespace ArenaRE;

/// <summary>Level map locks, step-on triggers, teleport targets, lights, automap notes, and creature-opened doors.</summary>
public class VoxelGridAnnotations
{
    private readonly Dictionary<Vec2i, int> locks = [];
    private readonly List<MifTrigger> triggers = [];
    private readonly HashSet<Vec2i> firedTriggers = [];
    private readonly List<MifLight> staticLights = [];
    private readonly Dictionary<Vec2i, string> automapNotes = [];
    private readonly List<Vec2i>[] doorTrackingLists = [[], [], []];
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
        doorTrackingLists[0].Clear();
        doorTrackingLists[1].Clear();
        doorTrackingLists[2].Clear();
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
        {
            var lk = mifLocks[i];
            var key = lk.X == 0xFF && lk.Y == 0xFF ? new Vec2i(-1 - i, -1) : new Vec2i(lk.X, lk.Y);
            locks[key] = lk.LockLevel;
        }

        triggers.Clear();
        triggers.AddRange(mifTriggers);
        targets = mifTargets;
        staticLights.Clear();
        staticLights.AddRange(lights);
    }

    /// <summary>Replaces the active floor teleport/spawn target list after quest flat placement consumes slots.</summary>
    public void SetTargets(IReadOnlyList<Vec2i> updatedTargets) => targets = updatedTargets;

    /// <summary>Replaces active locks and triggers with persisted floor-state snapshots while preserving targets and lights.</summary>
    public void ApplyPersistedStates(IReadOnlyList<MifLock> savedLocks, IReadOnlyList<MifTrigger> savedTriggers)
    {
        locks.Clear();

        for (var i = 0; i < savedLocks.Count; i++)
        {
            var lk = savedLocks[i];
            var key = lk.X == 0xFF && lk.Y == 0xFF ? new Vec2i(-1 - i, -1) : new Vec2i(lk.X, lk.Y);
            locks[key] = lk.LockLevel;
        }

        triggers.Clear();
        triggers.AddRange(savedTriggers);
        firedTriggers.Clear();
    }

    /// <summary>Builds a trigger snapshot where one-shot fired triggers are marked consumed (<c>0xFF, 0xFF</c>).</summary>
    public List<MifTrigger> BuildPersistedTriggers()
    {
        var list = new List<MifTrigger>(triggers.Count);

        for (var i = 0; i < triggers.Count; i++)
        {
            var trig = triggers[i];

            if (firedTriggers.Contains(new(trig.X, trig.Y)))
                list.Add(new(0xFF, 0xFF, trig.TextIndex, trig.SoundIndex));
            else list.Add(trig);
        }

        return list;
    }

    /// <summary>Builds a lock list snapshot from active map locks.</summary>
    public List<MifLock> BuildPersistedLocks()
    {
        var list = new List<MifLock>(locks.Count);

        foreach (var (tile, level) in locks)
        {
            if (tile.X < 0)
                list.Add(new(0xFF, 0xFF, level));
            else list.Add(new(tile.X, tile.Y, level));
        }

        return list;
    }

    /// <summary>
    /// Collects all lock entries matching <paramref name="targetTag"/> with their 1-based remaining loop counter,
    /// replacing matched active coordinates with unique tombstones while preserving table order and count.
    /// </summary>
    public void TombstoneRiddleLocks(int targetTag, List<(Vec2i Tile, int Remaining)> matched)
    {
        matched.Clear();

        if (targetTag <= 0 || locks.Count == 0)
            return;

        var ordered = new List<(Vec2i Tile, int Level)>(locks.Count);

        foreach (var kv in locks)
            ordered.Add((kv.Key, kv.Value));

        var changed = false;

        for (var i = 0; i < ordered.Count; i++)
        {
            var (tile, level) = ordered[i];

            if (level != targetTag)
                continue;

            matched.Add((tile, ordered.Count - i));

            if (tile.X >= 0)
            {
                ordered[i] = (new(-1 - i, -1), level);
                changed = true;
            }
        }

        if (!changed)
            return;

        locks.Clear();

        for (var i = 0; i < ordered.Count; i++)
            locks[ordered[i].Tile] = ordered[i].Level;
    }

    /// <summary>Records a door tile opened automatically by a creature during collision sampling.</summary>
    public void AddCreatureOpenedDoor(Vec2i doorTile) => doorTrackingLists[0].Add(doorTile);

    /// <summary>Drains door tiles opened by creatures so door simulation steps and auto-closes them.</summary>
    public void DrainCreatureOpenedDoors(List<Vec2i> destination)
    {
        var pending = doorTrackingLists[0];

        if (pending.Count == 0)
            return;

        destination.AddRange(pending);
        pending.Clear();
    }

    /// <summary>Clears the per-tick lists of just-closed doors and dual-stepped first-face door progress.</summary>
    public void ClearJustClosedDoors()
    {
        doorTrackingLists[1].Clear();
        doorTrackingLists[2].Clear();
    }

    /// <summary>Records the post-first-step progress of a door whose two faces both step on the current tick.</summary>
    public void SetDoorFirstFaceProgress(Vec2i doorTile, int progress) =>
        doorTrackingLists[2].Add(new((doorTile.X & 0xFF) | ((doorTile.Y & 0xFF) << 8), progress));

    /// <summary>
    /// Looks up the post-first-step progress recorded for a dual-stepped door at (<paramref name="col"/>, <paramref name="row"/>).
    /// </summary>
    public bool TryGetDoorFirstFaceProgress(int col, int row, out int progress)
    {
        var key = (col & 0xFF) | ((row & 0xFF) << 8);
        var entries = doorTrackingLists[2];

        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].X == key)
            {
                progress = entries[i].Y;
                return true;
            }
        }

        progress = 0;
        return false;
    }

    /// <summary>Records a door tile that just transitioned from opening step 1 to 0 on this tick.</summary>
    public void AddJustClosedDoor(Vec2i doorTile) => doorTrackingLists[1].Add(doorTile);

    /// <summary>
    /// Returns whether a closing door at (<paramref name="col"/>, <paramref name="row"/>) just reached progress 0 this tick.
    /// </summary>
    public bool WasDoorJustClosed(int col, int row)
    {
        var closed = doorTrackingLists[1];

        for (var i = 0; i < closed.Count; i++)
        {
            if (closed[i].X == col && closed[i].Y == row)
                return true;
        }

        return false;
    }
}
