namespace ArenaRE;

/// <summary>Handles voxel door opening, closing animation, key/lockpick/Open-spell door unlocking, and riddle doors.</summary>
[Level]
public class LevelDoorAnimator(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelDoorState doorState,
    LevelLockService locks)
{
    private readonly List<Vec2i> drainedCreatureDoors = [];
    private readonly List<(Vec2i Tile, int OrderKey)> stepOrderScratch = [];
    private int detailRings = 10;

    /// <summary>Gets or sets the active 3D concentric-ring reach used to step doors matching the wall pass.</summary>
    public int DetailRings
    {
        get => detailRings;
        set => detailRings = Math.Clamp(value, 1, 64);
    }

    /// <summary>Interacts with a voxel door, unlocking if locked or opening directly if unlocked.</summary>
    public bool InteractDoor(int tx, int ty, ushort wall)
    {
        if ((wall & 0x0E00) != 0)
            return false;

        var coord = new Vec2i(tx, ty);

        if (grid.Annotations.Locks.TryGetValue(coord, out var lockLevel) && lockLevel > 0)
            return TryUnlockDoor(coord, lockLevel, wall);

        OpenDoor(tx, ty, wall);
        return true;
    }

    /// <summary>Opens any door whose key-unlock modal was just dismissed.</summary>
    public void CompletePendingKeyDoorOpen()
    {
        if (!doorState.PendingKeyDoorOpen.HasValue)
            return;

        var (tile, wall) = doorState.PendingKeyDoorOpen.Value;
        doorState.PendingKeyDoorOpen = null;
        OpenDoor(tile.X, tile.Y, wall);
    }

    /// <summary>Rebuilds tracked active doors from any open or animating door voxels in the grid.</summary>
    public void RebuildActiveDoorsFromGrid()
    {
        var activeDoors = doorState.ActiveDoors;
        activeDoors.Clear();

        for (var ty = 0; ty < LevelVoxelGrid.GridDim; ty++)
        {
            for (var tx = 0; tx < LevelVoxelGrid.GridDim; tx++)
            {
                var wall = grid.GetWall(tx, ty);

                if (LevelVoxelGrid.ClassifyWall(wall) == VoxelWallKind.Door && ((wall >> 8) & 0x0F) != 0)
                    activeDoors.Add(new(new(tx, ty), 0, (wall & 0x0100) != 0));
            }
        }
    }

    /// <summary>Unlocks and opens all doors in <see cref="VoxelGridAnnotations.Locks"/> matching <paramref name="targetTag"/>.</summary>
    public int UnlockRiddleDoors(int targetTag)
    {
        var matchedTiles = new List<(Vec2i Tile, int Remaining)>();
        grid.Annotations.TombstoneRiddleLocks(targetTag, matchedTiles);

        for (var i = 0; i < matchedTiles.Count; i++)
        {
            var (tile, rem) = matchedTiles[i];

            if (tile.X < 0)
            {
                sounds.EnqueueSpatial("OPENDOOR.VOC", new(-4096, -4096, 0), 0.90f, LevelSoundQueue.AutoPriority, 6, rem);
                continue;
            }

            var wall = grid.GetWall(tile.X, tile.Y);

            if (LevelVoxelGrid.ClassifyWall(wall) == VoxelWallKind.Door)
                OpenDoor(tile.X, tile.Y, (ushort)(wall | 0x0200), rem);
            else
            {
                var (openSfx, openSoundId) = LevelDoorRules.GetDoorInitialOpenSound(wall);
                sounds.EnqueueSpatial(
                    openSfx ?? LevelDoorRules.GetDoorOpenSound(wall),
                    LevelDoorRules.TileCenter(tile.X, tile.Y),
                    0.90f,
                    LevelSoundQueue.AutoPriority,
                    openSoundId,
                    rem);
            }
        }

        return matchedTiles.Count;
    }

    /// <summary>Advances opening/closing animation on all active voxel doors and creature-opened doors.</summary>
    public void StepActiveDoors()
    {
        grid.Annotations.ClearJustClosedDoors();
        DrainCreatureDoorsIntoActive();
        var cam = motor.CameraPosition;
        var playerCol = cam.X >> 7;
        var playerRow = cam.Y >> 7;
        var activeDoors = doorState.ActiveDoors;

        if (activeDoors.Count == 0)
            return;

        var reach = motor.Position.Z < 0 ? Math.Max(1, detailRings >> 1) : detailRings;
        stepOrderScratch.Clear();

        for (var i = 0; i < activeDoors.Count; i++)
        {
            var tile = activeDoors[i].Tile;
            var dx = tile.X - playerCol;
            var dy = tile.Y - playerRow;
            var ring = Math.Max(Math.Abs(dx), Math.Abs(dy));

            if (ring <= reach)
                stepOrderScratch.Add((tile, ComputeConcentricRingOrderKey(dx, dy, ring, reach)));
        }

        stepOrderScratch.Sort(static (a, b) => a.OrderKey.CompareTo(b.OrderKey));

        for (var i = 0; i < stepOrderScratch.Count; i++)
        {
            var idx = FindActiveDoorIndex(activeDoors, stepOrderScratch[i].Tile);

            if (idx >= 0)
                StepSingleDoor(activeDoors, idx, playerCol, playerRow);
        }
    }

    private static int ComputeConcentricRingOrderKey(int dx, int dy, int ring, int reach)
    {
        if (ring == 0)
            return int.MaxValue;

        int step;
        int octant;

        if (Math.Abs(dy) == ring)
        {
            step = ring - Math.Abs(dx);
            octant = dy < 0 ? (dx <= 0 ? 0 : 1) : (dx >= 0 ? 2 : 3);
        }
        else
        {
            step = ring - Math.Abs(dy);
            octant = dy <= 0 ? (dx < 0 ? 4 : 5) : (dx > 0 ? 6 : 7);
        }

        return ((reach - ring) << 16) | (step << 4) | octant;
    }

    private static int FindActiveDoorIndex(List<ActiveDoorEntry> activeDoors, Vec2i tile)
    {
        for (var i = 0; i < activeDoors.Count; i++)
        {
            if (activeDoors[i].Tile == tile)
                return i;
        }

        return -1;
    }

    /// <summary>Starts or resumes opening a voxel door at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public void OpenDoor(int tx, int ty, ushort wall) => OpenDoor(tx, ty, wall, -1);

    private void OpenDoor(int tx, int ty, ushort wall, int dosSoundTileOverride)
    {
        var doorPos = LevelDoorRules.TileCenter(tx, ty);

        if (TryResumeExistingDoor(tx, ty, wall, doorPos, dosSoundTileOverride))
            return;

        var progress = (wall >> 9) & 0x07;

        if (progress == 0)
            progress = 1;

        var (openSfx, openSoundId) = LevelDoorRules.GetDoorInitialOpenSound(wall);

        if (openSfx != null)
        {
            if (dosSoundTileOverride >= 0)
                sounds.EnqueueSpatial(openSfx, doorPos, 0.90f, LevelSoundQueue.AutoPriority, openSoundId, dosSoundTileOverride);
            else sounds.EnqueueAtPlayer(openSfx, doorPos, 0.90f, LevelSoundQueue.AutoPriority, openSoundId);
        }

        grid.SetWall(tx, ty, LevelDoorStepRules.PackDoorWallWord(wall, progress, false));
        doorState.ActiveDoors.Add(new(new(tx, ty), 0, false));
    }

    private bool TryResumeExistingDoor(int tx, int ty, ushort wall, Vec3i doorPos, int dosSoundTileOverride)
    {
        var activeDoors = doorState.ActiveDoors;

        for (var i = 0; i < activeDoors.Count; i++)
        {
            if (activeDoors[i].Tile.X != tx || activeDoors[i].Tile.Y != ty)
                continue;

            var existing = activeDoors[i];

            if (existing.Closing)
            {
                var (resumeSfx, resumeSoundId) = LevelDoorRules.GetDoorInitialOpenSound(wall);

                if (dosSoundTileOverride >= 0)
                {
                    sounds.EnqueueSpatial(
                        resumeSfx ?? LevelDoorRules.GetDoorOpenSound(wall),
                        doorPos,
                        0.90f,
                        LevelSoundQueue.AutoPriority,
                        resumeSoundId,
                        dosSoundTileOverride);
                }
                else sounds.EnqueueAtPlayer(LevelDoorRules.GetDoorOpenSound(wall), doorPos, 0.90f);
            }

            existing.Closing = false;
            existing.HoldTicks = LevelDoorRules.AutoCloseDelayTicks;
            activeDoors[i] = existing;
            return true;
        }

        return false;
    }

    private bool TryUnlockDoor(Vec2i coord, int lockLevel, ushort wall)
    {
        var player = session.Player;

        if (lockLevel is >= 1 and <= 255 && player.Pack.TryConsumeKey((byte)lockLevel))
        {
            grid.Annotations.Locks.Remove(coord);
            doorState.PendingModalMessage = locks.FormatKeyMessage(lockLevel, false);
            doorState.PendingKeyDoorOpen = (coord, wall);
            return true;
        }

        if (doorState.OpenSpellPower > 0)
            return UnlockDoorIfAllowed(coord, wall, locks.TryOpenSpell(lockLevel), false);

        if (!locks.IsPilferingArmed)
        {
            locks.ShowLockedDoorMessage(lockLevel);
            return true;
        }

        locks.DisarmLockpick();

        if (player.Pack.HasPickFailedAt(coord))
        {
            locks.ShowActionFailMessage(15);
            return true;
        }

        if (lockLevel >= LevelDoorRules.MagicLockMinLevel)
        {
            locks.ShowLockedDoorMessage(lockLevel);
            return true;
        }

        return UnlockDoorIfAllowed(coord, wall, locks.RollLockpick(lockLevel).Succeeded, true);
    }

    private bool UnlockDoorIfAllowed(Vec2i coord, ushort wall, bool succeeded, bool recordFailedPick)
    {
        if (succeeded)
        {
            grid.Annotations.Locks.Remove(coord);
            locks.ShowActionSuccessMessage(15);
            OpenDoor(coord.X, coord.Y, wall);
            return true;
        }

        if (recordFailedPick)
            session.Player.Pack.RecordPickFailedSquare(coord);

        locks.ShowActionFailMessage(15);
        return true;
    }

    private void DrainCreatureDoorsIntoActive()
    {
        drainedCreatureDoors.Clear();
        grid.Annotations.DrainCreatureOpenedDoors(drainedCreatureDoors);
        var activeDoors = doorState.ActiveDoors;

        for (var i = 0; i < drainedCreatureDoors.Count; i++)
        {
            var tile = drainedCreatureDoors[i];
            var exists = false;

            for (var j = 0; j < activeDoors.Count; j++)
            {
                if (activeDoors[j].Tile == tile)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
                activeDoors.Add(new(tile, LevelDoorRules.AutoCloseDelayTicks, false));
        }
    }

    private void StepSingleDoor(List<ActiveDoorEntry> activeDoors, int index, int playerCol, int playerRow)
    {
        var door = activeDoors[index];
        var stepCount = CountVisibleDoorFaces(door.Tile.X, door.Tile.Y, playerCol, playerRow);

        for (var step = 0; step < stepCount; step++)
        {
            if (!StepSingleDoorOnce(activeDoors, index, playerCol, playerRow))
                return;

            if (step == 0 && stepCount == 2)
            {
                var firstProg = (grid.GetWall(door.Tile.X, door.Tile.Y) >> 9) & 0x07;
                grid.Annotations.SetDoorFirstFaceProgress(door.Tile, firstProg);
            }
        }
    }

    private int CountVisibleDoorFaces(int col, int row, int playerCol, int playerRow)
    {
        var nsRow = row >= playerRow ? row - 1 : row + 1;
        var ewCol = col >= playerCol ? col - 1 : col + 1;
        var count = 0;

        if (grid.InBounds(col, nsRow) && !LevelDoorStepRules.IsNeighborOccluding(grid.GetWall(col, nsRow)))
            count++;

        if (grid.InBounds(ewCol, row) && !LevelDoorStepRules.IsNeighborOccluding(grid.GetWall(ewCol, row)))
            count++;

        return count;
    }

    private bool StepSingleDoorOnce(List<ActiveDoorEntry> activeDoors, int index, int playerCol, int playerRow)
    {
        var door = activeDoors[index];
        var wall = grid.GetWall(door.Tile.X, door.Tile.Y);

        if (LevelVoxelGrid.ClassifyWall(wall) != VoxelWallKind.Door)
        {
            activeDoors.RemoveAt(index);
            return false;
        }

        var (nextProgress, nextClosing, playStepSound, justClosed) =
            LevelDoorStepRules.AdvanceDoorStep(wall, door.Tile, playerCol, playerRow);

        if (playStepSound)
            EnqueueDoorSound(door.Tile, LevelDoorRules.GetDoorStepOpenSound(wall));

        if (justClosed)
        {
            grid.Annotations.AddJustClosedDoor(door.Tile);
            EnqueueDoorSound(door.Tile, LevelDoorRules.GetDoorCloseSoundEntry(wall));
            grid.SetWall(door.Tile.X, door.Tile.Y, LevelDoorStepRules.PackDoorWallWord(wall, 0, false));
            activeDoors.RemoveAt(index);
            return false;
        }

        grid.SetWall(door.Tile.X, door.Tile.Y, LevelDoorStepRules.PackDoorWallWord(wall, nextProgress, nextClosing));
        door.Closing = nextClosing;
        activeDoors[index] = door;
        return true;
    }

    private void EnqueueDoorSound(Vec2i tile, (string? Sfx, int SoundId) entry)
    {
        if (entry.Sfx == null)
            return;

        sounds.EnqueueSpatial(
            entry.Sfx,
            LevelDoorRules.TileCenter(tile.X, tile.Y),
            0.85f,
            LevelSoundQueue.AutoPriority,
            entry.SoundId,
            LevelDoorStepRules.PackDoorSoundTileWord(tile));
    }
}
