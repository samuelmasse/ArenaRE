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
    private const int DoorNearRadius = 2;

    private readonly List<Vec2i> drainedCreatureDoors = [];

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
        if (targetTag <= 0 || grid.Annotations.Locks.Count == 0)
            return 0;

        var matchedTiles = new List<(Vec2i Tile, int Remaining)>();
        var remaining = grid.Annotations.Locks.Count;

        foreach (var kv in grid.Annotations.Locks)
        {
            if (kv.Value == targetTag)
                matchedTiles.Add((kv.Key, remaining));

            remaining--;
        }

        for (var i = 0; i < matchedTiles.Count; i++)
        {
            var (tile, rem) = matchedTiles[i];
            grid.Annotations.Locks.Remove(tile);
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

        for (var i = activeDoors.Count - 1; i >= 0; i--)
            StepSingleDoor(activeDoors, i, playerCol, playerRow);
    }

    /// <summary>Starts or resumes opening a voxel door at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public void OpenDoor(int tx, int ty, ushort wall) => OpenDoor(tx, ty, wall, -1);

    private void OpenDoor(int tx, int ty, ushort wall, int dosSoundTileOverride)
    {
        var doorPos = LevelDoorRules.TileCenter(tx, ty);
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
            return;
        }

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

        WriteDoorProgress(tx, ty, wall, progress, false);
        activeDoors.Add(new(new(tx, ty), 0, false));
    }

    private bool TryUnlockDoor(Vec2i coord, int lockLevel, ushort wall)
    {
        var player = session.Player;
        var doorPos = LevelDoorRules.TileCenter(coord.X, coord.Y);

        if (lockLevel is >= 1 and <= 255 && player.Pack.TryConsumeKey((byte)lockLevel))
        {
            grid.Annotations.Locks.Remove(coord);
            doorState.PendingModalMessage = locks.FormatKeyMessage(lockLevel, false);
            doorState.PendingKeyDoorOpen = (coord, wall);
            return true;
        }

        if (doorState.OpenSpellPower > 0)
            return TryUnlockDoorWithSpell(coord, lockLevel, wall, doorPos);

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

        return TryUnlockDoorWithLockpick(coord, lockLevel, wall, doorPos);
    }

    private bool TryUnlockDoorWithSpell(Vec2i coord, int lockLevel, ushort wall, Vec3i doorPos)
    {
        if (locks.TryOpenSpell(lockLevel))
        {
            grid.Annotations.Locks.Remove(coord);
            locks.ShowActionSuccessMessage(15);
            OpenDoor(coord.X, coord.Y, wall);
            return true;
        }

        locks.ShowActionFailMessage(15);
        return true;
    }

    private bool TryUnlockDoorWithLockpick(Vec2i coord, int lockLevel, ushort wall, Vec3i doorPos)
    {
        var roll = locks.RollLockpick(lockLevel);

        if (roll.Succeeded)
        {
            grid.Annotations.Locks.Remove(coord);
            locks.ShowActionSuccessMessage(15);
            OpenDoor(coord.X, coord.Y, wall);
            return true;
        }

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

        if (grid.InBounds(col, nsRow) && !IsNeighborOccluding(grid.GetWall(col, nsRow)))
            count++;

        if (grid.InBounds(ewCol, row) && !IsNeighborOccluding(grid.GetWall(ewCol, row)))
            count++;

        return Math.Max(1, count);
    }

    private static bool IsNeighborOccluding(ushort nbWord) =>
        (nbWord & 0xFF) == (nbWord >> 8) && ((short)nbWord > 0 || (nbWord >> 12) == 0xD);

    private bool StepSingleDoorOnce(List<ActiveDoorEntry> activeDoors, int index, int playerCol, int playerRow)
    {
        var door = activeDoors[index];
        var wall = grid.GetWall(door.Tile.X, door.Tile.Y);

        if (LevelVoxelGrid.ClassifyWall(wall) != VoxelWallKind.Door)
        {
            activeDoors.RemoveAt(index);
            return false;
        }

        var progress = (wall >> 9) & 0x07;
        var isClosing = (wall & 0x0100) != 0;
        var playerNear = Math.Abs(playerCol - door.Tile.X) <= DoorNearRadius
            && Math.Abs(playerRow - door.Tile.Y) <= DoorNearRadius;

        var stepDelta = playerNear || !isClosing ? 1 : -1;
        var nextClosing = !playerNear && isClosing;

        if (!playerNear && !isClosing)
            EnqueueDoorStepSound(door.Tile, wall);

        var nextProgress = progress + stepDelta;

        if (nextProgress >= 7)
        {
            nextProgress = 7;

            if (!playerNear)
                nextClosing = true;
        }

        if (nextProgress <= 0)
        {
            grid.Annotations.AddJustClosedDoor(door.Tile);
            EnqueueDoorCloseSound(door.Tile, wall);
            WriteDoorProgress(door.Tile.X, door.Tile.Y, wall, 0, false);
            activeDoors.RemoveAt(index);
            return false;
        }

        WriteDoorProgress(door.Tile.X, door.Tile.Y, wall, nextProgress, nextClosing);
        door.Closing = nextClosing;
        activeDoors[index] = door;
        return true;
    }

    private void EnqueueDoorStepSound(Vec2i tile, ushort wall)
    {
        var (sfx, soundId) = LevelDoorRules.GetDoorStepOpenSound(wall);

        if (sfx == null)
            return;

        var tileWord = ((tile.Y & 0xFF) << 8) | ((tile.X & 0x7F) << 1);
        sounds.EnqueueSpatial(sfx, LevelDoorRules.TileCenter(tile.X, tile.Y), 0.85f, LevelSoundQueue.AutoPriority, soundId, tileWord);
    }

    private void EnqueueDoorCloseSound(Vec2i tile, ushort wall)
    {
        var (sfx, soundId) = LevelDoorRules.GetDoorCloseSoundEntry(wall);

        if (sfx == null)
            return;

        var tileWord = ((tile.Y & 0xFF) << 8) | ((tile.X & 0x7F) << 1);
        sounds.EnqueueSpatial(sfx, LevelDoorRules.TileCenter(tile.X, tile.Y), 0.85f, LevelSoundQueue.AutoPriority, soundId, tileWord);
    }

    private void WriteDoorProgress(int tx, int ty, ushort wall, int progress, bool closing)
    {
        var next = (ushort)((wall & 0xF0FF) | ((progress & 0x07) << 9) | (closing ? 0x0100 : 0));
        grid.SetWall(tx, ty, next);
    }
}
