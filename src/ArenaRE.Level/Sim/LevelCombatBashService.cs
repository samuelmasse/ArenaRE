namespace ArenaRE;

/// <summary>Handles bashing closed city building doorways, breakable flats, and locked dungeon doors.</summary>
[Level]
public class LevelCombatBashService(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelDoorSystem doors,
    LevelSoundQueue sounds,
    LevelCombatState state,
    LevelCombatDamageRoller roller)
{
    /// <summary>Attempts to bash a closed building wall, breakable flat, or locked door directly ahead of the player.</summary>
    public CombatBashObjectOutcome BashWallOrDoor()
    {
        var (tx, ty) = ComputeAheadTile();

        if (!grid.InBounds(tx, ty))
            return CombatBashObjectOutcome.None;

        var tile = grid.GetWall(tx, ty);

        if ((short)tile >= 0)
        {
            TryBashClosedCityWall(tx, ty, tile);
            return CombatBashObjectOutcome.None;
        }

        var tileKind = tile >> 12;

        if (tileKind == 8)
        {
            if (grid.Meta.Inf == null
                || !grid.Meta.Inf.ItemFlats.TryGetValue(LevelCombatRules.BreakableFlatItemId, out var breakableFlat)
                || (tile & 0xFF) != (breakableFlat & 0xFF))
            {
                return CombatBashObjectOutcome.None;
            }

            return BashObjectOrDoor(tx, ty, tile, false, 0, LevelCombatRules.WallBreakToughness);
        }

        if (tileKind == 0x0B)
        {
            if (!grid.Annotations.Locks.TryGetValue(new(tx, ty), out var lockLevel) || lockLevel <= 0)
                return CombatBashObjectOutcome.None;

            return BashObjectOrDoor(tx, ty, tile, true, lockLevel, lockLevel * 5);
        }

        return CombatBashObjectOutcome.None;
    }

    /// <summary>Resolves bashing a closed city or wilderness building doorway trigger.</summary>
    public CombatBashWallOutcome BashClosedWall(int tx, int ty, ushort wall, int triggerIndex)
    {
        sounds.EnqueueSpatial("BASH.VOC", LevelCombatMath.TileCenter(tx, ty), 0.95f);

        var isWild = grid.Meta.AreaKind == ArenaAreaKind.Wilderness;
        var buildingKind = ReadTriggerBuildingKind(triggerIndex, isWild);

        if (!doors.IsBuildingClosed(buildingKind))
            return CombatBashWallOutcome.BuildingOpen;

        if (LevelCombatMath.CheckCrimeSeen(session.Player.Identity.Level, session.Rng))
        {
            CallGuardsForCrime();
            return CombatBashWallOutcome.CaughtByGuards;
        }

        var strength = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Strength];

        if ((short)roller.RollPercent() > (short)(strength >> 3))
            return CombatBashWallOutcome.StrengthCheckFailed;

        session.State.Flags.PendingFlags |= LevelCombatRules.PendingFlagBrokenIn;
        doors.DispatchWallTrigger(tx, ty, wall);
        return CombatBashWallOutcome.BrokeIn;
    }

    /// <summary>Resolves bashing a breakable flat or locked door.</summary>
    public CombatBashObjectOutcome BashObjectOrDoor(
        int tx, int ty, ushort wall, bool isDoor, int lockLevel, int toughness)
    {
        var doorPos = LevelCombatMath.TileCenter(tx, ty);

        if (isDoor && lockLevel >= LevelCombatRules.MagicLockMinLevel)
        {
            sounds.EnqueueSpatial("BASH.VOC", doorPos, 0.90f);
            motor.ShowMessage("This lock cannot be bashed open.", 45);
            return CombatBashObjectOutcome.UnbashableLock;
        }

        sounds.EnqueueSpatial("BASH.VOC", doorPos, 0.95f);
        var bashDamage = roller.RollPlayerBashDamage();

        if (bashDamage.Damage < LevelCombatRules.BashMinDamage)
            return CombatBashObjectOutcome.TooWeak;

        CallGuardsForCrime();

        var roll = roller.RollPercent();
        var strength = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Strength];
        var scaledStrength = (ushort)((strength * 100u) >> 8);
        var threshold = (short)(ushort)(scaledStrength - (ushort)toughness);

        if (threshold < 0 || (short)roll > threshold)
            return CombatBashObjectOutcome.StrengthCheckFailed;

        if (!isDoor)
        {
            var brokenFlat = grid.Meta.Inf != null
                && grid.Meta.Inf.ItemFlats.TryGetValue(LevelCombatRules.BrokenFlatItemId, out var bf)
                ? (byte)(bf & 0xFF)
                : (byte)0;
            grid.SetWall(tx, ty, (ushort)(0x8000 | brokenFlat));
            sounds.EnqueueSpatial("LOCK.VOC", doorPos, 0.90f);
            return CombatBashObjectOutcome.BrokeFlat;
        }

        grid.Annotations.Locks.Remove(new(tx, ty));
        var openedTile = (ushort)(wall | LevelVoxelGrid.DoorOpenBit);
        grid.SetWall(tx, ty, openedTile);
        PlayDoorBashOpenSound(openedTile, doorPos);
        motor.ShowMessage("You smash the lock open!", 45);
        return CombatBashObjectOutcome.ForcedDoor;
    }

    private void TryBashClosedCityWall(int tx, int ty, ushort tile)
    {
        if (grid.Meta.AreaKind != ArenaAreaKind.City || grid.Meta.Inf == null)
            return;

        var lowByte = (byte)(tile & 0xFF);
        var highByte = (byte)((tile >> 8) & 0xFF);

        if (lowByte != highByte || lowByte == 0)
            return;

        var triggerIdx = FindMenuTriggerIndex(lowByte);

        if (triggerIdx >= 0)
            BashClosedWall(tx, ty, tile, triggerIdx);
    }

    private void CallGuardsForCrime()
    {
        var inCity = grid.Meta.AreaKind == ArenaAreaKind.City;
        var inGuardedInterior = grid.Meta.AreaKind == ArenaAreaKind.Interior
            && session.Geography.Place.BuildingKind is not (WorldGeography.BuildingKindCrypt or WorldGeography.BuildingKindTower);

        if (inCity || inGuardedInterior)
            state.ScheduleGuardAlert();
    }

    private (int Tx, int Ty) ComputeAheadTile()
    {
        var octant = ((motor.Heading + 0x0020) & 0x01FF) >> 6;
        var delta = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.AheadSquareOffsets[octant];
        var dy = (delta + 128) >> 8;
        var dx = (delta - (dy << 8)) >> 1;
        return (motor.TileX + dx, motor.TileY + dy);
    }

    private int FindMenuTriggerIndex(byte wallByte)
    {
        var inf = grid.Meta.Inf;

        if (inf == null)
            return -1;

        var menuIds = inf.Metadata.MenuTextureIds;
        var texId = wallByte & 0x3F;

        for (var i = 0; i < menuIds.Length; i++)
        {
            if (menuIds[i] == wallByte || menuIds[i] == texId)
                return i;
        }

        return -1;
    }

    private byte ReadTriggerBuildingKind(int triggerIndex, bool isWilderness)
    {
        var clamped = Math.Clamp(triggerIndex, 0, 15);
        var triggers = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.CombatTriggers;
        return isWilderness ? triggers.WildTriggerKinds[clamped] : triggers.CityTriggerKinds[clamped];
    }

    private void PlayDoorBashOpenSound(ushort wall, Vec3i position)
    {
        var voc = ((wall >> 6) & 0x03) switch
        {
            2 => "PORTC.VOC",
            3 => "GRIND.VOC",
            _ => "OPENDOOR.VOC",
        };
        sounds.EnqueueSpatial(voc, position, 0.90f);
    }
}
