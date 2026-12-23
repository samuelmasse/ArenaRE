namespace ArenaRE;

/// <summary>Executes Passwall, Create Wall, Create Pit, Create Floor, Open Lock, Wizard Lock, and drop-space checks.</summary>
[Level]
public class LevelMagicWorldSpells(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelActorBag actors,
    LevelDoorSystem doors,
    LevelSoundQueue sounds,
    LevelMagicState state)
{
    /// <summary>Sets active Open Lock spell power and mirrors it onto <see cref="LevelDoorSystem"/>.</summary>
    public void SetOpenSpellPower(int value)
    {
        var clamped = Math.Max(0, value);
        state.World.OpenSpellPower = clamped;
        doors.OpenSpellPower = clamped;
    }

    /// <summary>Clears all pending wall, floor, open, and lock world spell charges.</summary>
    public void ClearWaitingWorldSpells()
    {
        state.World.WallSpellCount = 0;
        state.World.FloorSpellCount = 0;
        SetOpenSpellPower(0);
        state.World.LockSpellLevel = 0;
    }

    /// <summary>Applies any waiting wall, floor, open, or lock spell to the tile directly ahead of the player.</summary>
    public void TryApplyImmediateWorldSpellAhead()
    {
        var (tx, ty) = GetTileAhead(116);

        if (state.World.WallSpellCount != 0)
            TryApplyWallSpellAt(tx, ty);
        else if (state.World.FloorSpellCount != 0)
            TryApplyFloorSpellAt(tx, ty);
        else if (state.World.OpenSpellPower != 0)
            TryApplyOpenSpellAt(tx, ty);
        else if (state.World.LockSpellLevel != 0)
            TryApplyLockSpellAt(tx, ty);
    }

    /// <summary>Applies Passwall (&lt; 0) or Create Wall (&gt; 0) at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool TryApplyWallSpellAt(int tx, int ty)
    {
        if (state.World.WallSpellCount == 0)
            return false;

        if (!grid.InBounds(tx, ty) || grid.Meta.AreaKind == ArenaAreaKind.City)
        {
            ShowSpellFailed();
            return false;
        }

        if (state.World.WallSpellCount < 0)
            return TryPasswallAt(tx, ty);

        return TryCreateWallAt(tx, ty);
    }

    /// <summary>Applies Create Pit (&lt; 0) or Create Floor (&gt; 0) at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool TryApplyFloorSpellAt(int tx, int ty)
    {
        if (state.World.FloorSpellCount == 0
            || motor.Position.Z <= 0
            || !grid.InBounds(tx, ty)
            || grid.Meta.AreaKind == ArenaAreaKind.City)
        {
            return false;
        }

        if (IsTileOccupiedByPlayerOrActor(tx, ty))
        {
            ShowSpellFailed();
            return false;
        }

        if (state.World.FloorSpellCount < 0)
        {
            if (grid.GetWall(tx, ty) != 0 || grid.GetFloor(tx, ty) >= LevelVoxelGrid.ChasmFloorThreshold)
            {
                ShowSpellFailed();
                return false;
            }

            grid.SetFloor(tx, ty, LevelVoxelGrid.ChasmFloorThreshold);
            state.World.FloorSpellCount++;
            return true;
        }

        if (grid.GetFloor(tx, ty) < LevelVoxelGrid.ChasmFloorThreshold)
        {
            ShowSpellFailed();
            return false;
        }

        grid.SetFloor(tx, ty, 0);
        state.World.FloorSpellCount--;
        return true;
    }

    /// <summary>Attempts to unlock a locked door at (<paramref name="tx"/>, <paramref name="ty"/>) using active Open Lock power.</summary>
    public bool TryApplyOpenSpellAt(int tx, int ty)
    {
        if (state.World.OpenSpellPower <= 0 || !grid.InBounds(tx, ty))
            return false;

        var wall = grid.GetWall(tx, ty);

        if (LevelVoxelGrid.ClassifyWall(wall) != VoxelWallKind.Door)
            return false;

        var coord = new Vec2i(tx, ty);

        if (!grid.Annotations.Locks.TryGetValue(coord, out var lockLevel))
            return false;

        var opened = EvaluateOpenSpellRoll(lockLevel);
        SetOpenSpellPower(0);

        if (opened)
        {
            grid.Annotations.Locks.Remove(coord);
            grid.SetWall(tx, ty, (ushort)(wall | LevelVoxelGrid.DoorOpenBit));
            doors.RebuildActiveDoorsFromGrid();
            PlayDoorOpenSound(tx, ty, wall);
            ShowSpellSucceeded();
            return true;
        }

        ShowSpellFailed();
        return false;
    }

    /// <summary>Locks an unlocked door at (<paramref name="tx"/>, <paramref name="ty"/>) using active Wizard Lock level.</summary>
    public bool TryApplyLockSpellAt(int tx, int ty)
    {
        if (state.World.LockSpellLevel <= 0 || !grid.InBounds(tx, ty))
            return false;

        var wall = grid.GetWall(tx, ty);

        if (LevelVoxelGrid.ClassifyWall(wall) != VoxelWallKind.Door)
            return false;

        var coord = new Vec2i(tx, ty);

        if (grid.Annotations.Locks.ContainsKey(coord))
            return false;

        grid.Annotations.Locks[coord] = (byte)Math.Clamp(state.World.LockSpellLevel, 1, 255);
        grid.SetWall(tx, ty, (ushort)(wall & ~LevelVoxelGrid.DoorStateMask));
        state.World.LockSpellLevel = 0;
        sounds.EnqueueAtPlayer("LOCK.VOC", new(tx * 128 + 64, ty * 128 + 64, 48), 0.90f);
        ShowSpellSucceeded();
        return true;
    }

    /// <summary>Updates whether an item can be dropped at the player's current square and whether it would be lost.</summary>
    public bool CheckDropPlace()
    {
        var tx = motor.TileX;
        var ty = motor.TileY;
        var actorHere = grid.Meta.AreaKind is not (ArenaAreaKind.Wilderness or ArenaAreaKind.City)
            && IsActorAtTile(tx, ty);

        if ((grid.GetWall(tx, ty) & 0xFF) != 0 || actorHere)
        {
            session.State.Flags.UiFlags |= LevelMagicConstants.UiFlagNoRoomDrop;
            return false;
        }

        state.DropLostAtCurrentTile = grid.Meta.AreaKind is ArenaAreaKind.Wilderness or ArenaAreaKind.City
            || motor.IsInWater
            || grid.GetFloor(tx, ty) >= LevelVoxelGrid.ChasmFloorThreshold;
        session.State.Flags.UiFlags = (ushort)(session.State.Flags.UiFlags & ~LevelMagicConstants.UiFlagNoRoomDrop);
        return true;
    }

    /// <summary>Returns the tile coordinate <paramref name="distanceUnits"/> ahead of the player.</summary>
    public (int Tx, int Ty) GetTileAhead(int distanceUnits)
    {
        var (fx, fy) = motor.GetForwardVector();
        var tx = (motor.Position.X + (int)Math.Round(fx * distanceUnits)) >> 7;
        var ty = (motor.Position.Y + (int)Math.Round(fy * distanceUnits)) >> 7;
        return (tx, ty);
    }

    private bool TryPasswallAt(int tx, int ty)
    {
        var wallWord = grid.GetWall(tx, ty);
        var lo = (byte)(wallWord & 0xFF);
        var hi = (byte)(wallWord >> 8);

        if (wallWord == 0 || lo != hi || IsProtectedWallTexture(lo & 0x3F))
        {
            ShowSpellFailed();
            return false;
        }

        state.Events.RaiseTempWallChanged(tx, ty, false, LevelMagicConstants.TempWallAnimTicks);
        state.World.WallSpellCount++;
        return true;
    }

    private bool TryCreateWallAt(int tx, int ty)
    {
        if (grid.GetWall(tx, ty) != 0 || IsTileOccupiedByPlayerOrActor(tx, ty))
        {
            ShowSpellFailed();
            return false;
        }

        var wallByte = (byte)(((grid.GetFloor(tx, ty) >> 8) + 1) & 0xFF);

        if (wallByte == 0)
            wallByte = 1;

        grid.SetWall(tx, ty, (ushort)((wallByte << 8) | wallByte));
        state.Events.RaiseTempWallChanged(tx, ty, true, LevelMagicConstants.TempWallAnimTicks);
        state.World.WallSpellCount--;
        return true;
    }

    private bool EvaluateOpenSpellRoll(int lockLevel)
    {
        if (lockLevel <= LevelMagicConstants.OpenSpellAlwaysMaxLock
            && state.World.OpenSpellPower == LevelMagicConstants.OpenSpellAlwaysPower)
        {
            return true;
        }

        var levelDiff = (sbyte)(byte)(state.World.OpenSpellCasterLevel - lockLevel);
        var scaledDiff = (ushort)(levelDiff * 5);
        var threshold = (short)(ushort)(scaledDiff + state.World.OpenSpellPower);
        return (short)LevelMagicRules.RollPercent(session.Rng) <= threshold;
    }

    private bool IsProtectedWallTexture(int wallType)
    {
        if (grid.Meta.Inf == null)
            return false;

        var meta = grid.Meta.Inf.Metadata;

        if (wallType == meta.LevelUpTextureId || wallType == meta.LevelDownTextureId)
            return true;

        for (var i = 0; i < meta.MenuTextureIds.Length; i++)
        {
            if (meta.MenuTextureIds[i] == wallType)
                return true;
        }

        return false;
    }

    private bool IsTileOccupiedByPlayerOrActor(int tx, int ty) =>
        (motor.TileX == tx && motor.TileY == ty) || IsActorAtTile(tx, ty);

    private bool IsActorAtTile(int tx, int ty)
    {
        var ents = actors.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive && (ent.Flags & LevelEntFlags.Dead) == 0 && (ent.Position.X >> 7) == tx && (ent.Position.Y >> 7) == ty)
                return true;
        }

        return false;
    }

    private void PlayDoorOpenSound(int tx, int ty, ushort wall)
    {
        var (openSfx, openSoundId) = LevelDoorRules.GetDoorInitialOpenSound(wall);

        if (openSfx == null)
            return;

        sounds.EnqueueAtPlayer(
            openSfx, new(tx * 128 + 64, ty * 128 + 64, 48), 0.90f, LevelSoundQueue.AutoPriority, openSoundId);
    }

    /// <summary>Displays the classic armed-spell failure banner.</summary>
    public void ShowSpellFailed() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionFailText, 15);

    private void ShowSpellSucceeded() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.Doors.ActionSuccessText, 15);
}
