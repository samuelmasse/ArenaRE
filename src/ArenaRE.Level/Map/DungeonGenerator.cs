namespace ArenaRE;

/// <summary>Level-scoped procedural dungeon generator assembling RANDOM1.MIF floors into <see cref="LevelVoxelGrid"/>.</summary>
[Level]
public class DungeonGenerator(
    Log log,
    AppArenaContent content,
    WorldSession session,
    LevelDescriptor descriptor,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor)
{
    private DungeonLayoutPlan? activeLayout;
    private DungeonFloorResult? activeFloor;

    /// <summary>Gets the active multi-floor layout generated for this level, if a procedural dungeon was generated.</summary>
    public DungeonLayoutPlan? ActiveLayout => activeLayout;

    /// <summary>Gets the active generated floor result for this level, if a procedural dungeon was generated.</summary>
    public DungeonFloorResult? ActiveFloor => activeFloor;

    /// <summary>Attempts to generate and load the initial procedural dungeon floor into <see cref="LevelVoxelGrid"/>.</summary>
    public bool TryGenerateDungeon() => TryGenerateDungeon(0);

    /// <summary>Attempts to generate and load the active procedural dungeon floor with a stair arrival direction hint.</summary>
    public bool TryGenerateDungeon(int arrivalDirection)
    {
        if (!TryGenerateFloorForIndex(descriptor.FloorIndex, out var floorResult, out var inf))
            return false;

        var meta = session.State.Save.Meta;
        meta.SavedMapFlags = (ushort)(meta.SavedMapFlags & DungeonLocationRules.MapFlagDungeonClearMask);
        meta.SavedLevelFlags = (ushort)(meta.SavedLevelFlags | DungeonLocationRules.LevelFlagDungeon);

        if (floorResult.Layout.PostLayoutRngSeed != 0)
            session.Rng.Seed = floorResult.Layout.PostLayoutRngSeed;

        var mapSize = ApplyFloorToGrid(floorResult, inf);
        PlacePlayerInProceduralDungeon(floorResult, arrivalDirection);
        grid.RevealAutomapAround(motor.TileX, motor.TileY, content);
        log.Info(
            $"Generated procedural dungeon '{session.Geography.Location.LocationName}' " +
            $"floor {floorResult.FloorIndex + 1}/{floorResult.Layout.LevelCount} " +
            $"({mapSize.X}x{mapSize.Y}, seed=0x{floorResult.Layout.DungeonSeed:X8}, group={floorResult.ChunkGroup}, " +
            $"targets={floorResult.Annotations.Targets.Count}, lights={floorResult.Annotations.Lights.Count}, " +
            $"INF='{floorResult.Stairs.InfoFileName}').");
        return true;
    }

    /// <summary>Regenerates procedural dungeon floor <paramref name="targetFloor"/> in-place during stair transitions.</summary>
    public bool TryGenerateDungeonFloorInPlace(int targetFloor)
    {
        if (!TryGenerateFloorInPlace(targetFloor, out var floorResult, out var inf))
            return false;

        var mapSize = ApplyFloorToGrid(floorResult, inf);
        log.Info(
            $"Changed procedural dungeon '{session.Geography.Location.LocationName}' in-place to " +
            $"floor {floorResult.FloorIndex + 1}/{floorResult.Layout.LevelCount} " +
            $"({mapSize.X}x{mapSize.Y}, seed=0x{floorResult.Layout.DungeonSeed:X8}, group={floorResult.ChunkGroup}, " +
            $"INF='{floorResult.Stairs.InfoFileName}').");
        return true;
    }

    private bool TryGenerateFloorInPlace(int targetFloor, out DungeonFloorResult floorResult, out InfDescriptor? inf)
    {
        if (activeLayout.HasValue)
        {
            var layout = activeLayout.Value;

            if (!content.IsLoaded || (uint)targetFloor >= (uint)layout.LevelCount)
            {
                floorResult = default;
                inf = null;
                return false;
            }

            var dungeonAssets = content.Catalog.Tables.Domains.LevelSim.WorldGen.DungeonAssets;
            return DungeonLayoutRules.TryGenerateDungeonFloorFromLayout(
                content.Archive,
                dungeonAssets,
                layout,
                targetFloor,
                out floorResult,
                out inf);
        }

        return TryGenerateFloorForIndex(targetFloor, out floorResult, out inf);
    }

    private bool TryGenerateFloorForIndex(int floorIndex, out DungeonFloorResult floorResult, out InfDescriptor? inf)
    {
        floorResult = default;
        inf = null;

        if (!content.IsLoaded)
            return false;

        var dungeonAssets = content.Catalog.Tables.Domains.LevelSim.WorldGen.DungeonAssets;
        var isWildDungeon = (session.State.Flags.GameFlags & DungeonLocationRules.GameFlagWildSeed) != 0
            || session.Geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness;
        var gameFlags = isWildDungeon
            ? (ushort)(session.State.Flags.GameFlags | DungeonLocationRules.GameFlagWildSeed)
            : session.State.Flags.GameFlags;

        var locationSeed = ResolveEffectiveLocationSeed();
        var wildOrigin = session.Geography.Outdoor.WildBlockOrigin;
        var province = (byte)Math.Clamp(descriptor.ProvinceIndex, 0, 8);
        var localId = (byte)(descriptor.LocationId & 0xFF);
        var (q1Prov, q1Local, q2Prov, q2Local) = ResolveQuestFourFloorSlots();

        return DungeonLayoutRules.TryGenerateDungeonFloor(
            content.Archive,
            dungeonAssets,
            locationSeed,
            (ushort)wildOrigin.X,
            (ushort)wildOrigin.Y,
            gameFlags,
            province,
            localId,
            floorIndex,
            q1Prov,
            q1Local,
            q2Prov,
            q2Local,
            out floorResult,
            out inf);
    }

    private Vec2i ApplyFloorToGrid(DungeonFloorResult floorResult, InfDescriptor? inf)
    {
        activeLayout = floorResult.Layout;
        activeFloor = floorResult;

        var mapSize = new Vec2i(floorResult.Layout.MapWidth, floorResult.Layout.MapHeight);
        grid.Reset(mapSize, ArenaAreaKind.Dungeon, inf);
        grid.Meta.IsProceduralDungeon = true;

        if (inf != null)
            session.State.Carryover.Render.CaptureSkyPageTextResidue(inf.BuildPackedTextBytes());
        floorResult.Planes.FloorPlane.AsSpan().CopyTo(grid.FloorPlane);
        floorResult.Planes.WallPlane.AsSpan().CopyTo(grid.WallPlane);
        floorResult.Planes.CeilingPlane.AsSpan().CopyTo(grid.CeilingPlane);
        grid.Annotations.SetAnnotations(
            floorResult.Annotations.Locks,
            floorResult.Annotations.Triggers,
            floorResult.Annotations.Targets,
            floorResult.Annotations.Lights);

        session.Geography.Place.CurrentFloorLevel = floorResult.FloorIndex;
        session.State.Save.Meta.SavedInfName = floorResult.Stairs.InfoFileName;
        session.State.Save.Meta.SavedMapSize = mapSize;
        return mapSize;
    }

    private uint ResolveEffectiveLocationSeed()
    {
        if (descriptor.Seed != 0)
            return descriptor.Seed;

        if (session.Geography.Location.LocationSeed != 0)
            return session.Geography.Location.LocationSeed;

        var province = (byte)Math.Clamp(descriptor.ProvinceIndex, 0, 8);

        if (DungeonLocationRules.TryLoadProvince(session.ActiveCityData, province, out var prov))
        {
            var slotIdx = 32 + (descriptor.LocationId & 0x1F);

            if ((uint)slotIdx < (uint)prov.Locations.Count)
            {
                var loc = prov.Locations[slotIdx];
                return DungeonLocationRules.ComputeDungeonLocationSeed((ushort)loc.Position.X, (ushort)loc.Position.Y, province);
            }
        }

        return 1u;
    }

    private (byte Q1Prov, byte Q1Local, byte Q2Prov, byte Q2Local) ResolveQuestFourFloorSlots()
    {
        ref readonly var art = ref session.Quests.ArtifactQuest;
        return (art.Primary.Province, art.Primary.Local, art.Second.Province, art.Second.Local);
    }

    private void PlacePlayerInProceduralDungeon(DungeonFloorResult floor, int arrivalDirection)
    {
        if (arrivalDirection < 0 && floor.Stairs.DownStairTile.HasValue)
        {
            PlaceAdjacentToStair(floor.Stairs.DownStairTile.Value);
            return;
        }

        if (arrivalDirection > 0 || floor.FloorIndex > 0)
        {
            PlaceAdjacentToStair(floor.Stairs.UpStairTile);
            return;
        }

        var start = floor.StartPosition;
        var tx = start.PosX >> 7;
        var ty = start.PosY >> 7;

        if (grid.InBounds(tx, ty) && !grid.IsTileBlocked(tx, ty, 0))
        {
            var heading = (session.State.Flags.GameFlags & DungeonLocationRules.GameFlagWildSeed) != 0
                ? session.Geography.Outdoor.Heading
                : ChooseOpenHeading(tx, ty, 0);
            motor.Place(new(start.PosX, start.PosY, LevelPlayerMotor.StandingEyeHeight), heading);
            return;
        }

        PlaceAdjacentToStair(floor.Stairs.UpStairTile);
    }

    private void PlaceAdjacentToStair(Vec2i stairTile)
    {
        ReadOnlySpan<(int Dx, int Dy, int AwayHeading)> candidates = [(0, 1, 0), (1, 0, 128), (0, -1, 256), (-1, 0, 384)];

        for (var i = 0; i < candidates.Length; i++)
        {
            var tx = stairTile.X + candidates[i].Dx;
            var ty = stairTile.Y + candidates[i].Dy;

            if (!grid.InBounds(tx, ty) || grid.IsTileBlocked(tx, ty, 0))
                continue;

            var wx = (tx << 7) + LevelVoxelGrid.TileHalfUnits;
            var wy = (ty << 7) + LevelVoxelGrid.TileHalfUnits;
            motor.Place(new(wx, wy, LevelPlayerMotor.StandingEyeHeight), ChooseOpenHeading(tx, ty, candidates[i].AwayHeading));
            return;
        }

        var fallbackX = (stairTile.X << 7) + LevelVoxelGrid.TileHalfUnits;
        var fallbackY = ((stairTile.Y + 1) << 7) + LevelVoxelGrid.TileHalfUnits;
        motor.Place(new(fallbackX, fallbackY, LevelPlayerMotor.StandingEyeHeight), 0);
    }

    private int ChooseOpenHeading(int tx, int ty, int preferredHeading)
    {
        var (dx, dy) = HeadingToDelta(preferredHeading);

        if (!grid.IsTileBlocked(tx + dx, ty + dy, 0))
            return preferredHeading;

        if (!grid.IsTileBlocked(tx, ty + 1, 0))
            return 0;

        if (!grid.IsTileBlocked(tx + 1, ty, 0))
            return 128;

        if (!grid.IsTileBlocked(tx, ty - 1, 0))
            return 256;

        if (!grid.IsTileBlocked(tx - 1, ty, 0))
            return 384;

        return preferredHeading;
    }

    private static (int Dx, int Dy) HeadingToDelta(int heading) => (heading & 0x1FF) switch
    {
        128 => (1, 0),
        256 => (0, -1),
        384 => (-1, 0),
        _ => (0, 1),
    };
}
