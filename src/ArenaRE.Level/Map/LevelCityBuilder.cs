namespace ArenaRE;

/// <summary>Assembles procedural city base templates, 20x20 city blocks, directory records, and player placement.</summary>
[Level]
public class LevelCityBuilder(
    Log log,
    WorldSession session,
    WorldCityQuestGenerator cityQuestGenerator,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelCityLocationBuilder locBuilder,
    LevelCityDirectory directory,
    LevelCityTownsfolkSpawner townsfolkSpawner)
{
    private const int WorldMaxUnits = LevelVoxelGrid.GridDim * LevelVoxelGrid.TileUnits;
    private const ushort MapFlagOutdoors = 0b0000_0000_0000_0100;
    private const ushort MapFlagFullDaylight = 0b1000_0000_0000_0000;
    private const ushort FloorRemapChasmA = 0x0C00;
    private const ushort FloorRemapChasmB = 0x0E00;
    private const ushort FloorRemapWater = 0x0D00;

    /// <summary>Generates a procedural city into <see cref="LevelVoxelGrid"/> and places the player and street townsfolk.</summary>
    public bool GenerateCity(int provinceIndex, int locationId)
    {
        var loc = locBuilder.BuildCityLocation(provinceIndex, locationId);
        locBuilder.ApplyLocationToGeography(loc, ArenaAreaKind.City);
        session.Geography.ApplyOutdoorWeather(session.Rng, session.Clock.SkyDay);
        session.Geography.Weather.ConsumePreLevelWeatherDropInitRng(session.Rng);

        var content = session.Content;
        var infName = CityLocationRules.SelectOutdoorInfName(
            false,
            loc.Coords.ClimateCode,
            session.Geography.Weather.ActiveWeatherCode,
            content.Catalog.Tables.Domains.LevelSim.WorldGen);
        var inf = locBuilder.LoadInfDescriptor(infName);

        if (!content.Archive.TryReadAllBytes(loc.Template.TemplateMifName, out var baseBytes))
            return false;

        var baseMif = MifMap.Parse(baseBytes);
        var mapSize = new Vec2i(
            baseMif.GridSize.X > 0 ? Math.Min(baseMif.GridSize.X, LevelVoxelGrid.GridDim) : LevelVoxelGrid.GridDim,
            baseMif.GridSize.Y > 0 ? Math.Min(baseMif.GridSize.Y, LevelVoxelGrid.GridDim) : LevelVoxelGrid.GridDim);

        ApplyBaseTemplate(baseMif, mapSize, inf);
        CityPlanRules.PostprocessCityWallPlane(grid.WallPlane, mapSize.X, mapSize.Y);

        if (!loc.Template.IsImperial)
            StampProceduralCityBlocks(loc);

        directory.PopulateCityInfo(loc, inf);
        cityQuestGenerator.GeneratePlaceQuests();
        directory.ExportCityWildernessBlocks(mapSize);
        UpdateSaveMetadata(infName, mapSize);
        PlacePlayerInCity(baseMif);
        townsfolkSpawner.SpawnCityTownsfolk(15, mapSize);
        grid.RevealAutomapAround(motor.TileX, motor.TileY, content);
        log.Info(
            $"Generated city '{loc.Identity.LocationName}' (template={loc.Template.TemplateMifName}, INF={infName}, " +
            $"climate={loc.Coords.ClimateCode}, buildings={session.Geography.CityBuildings.Count}).");
        return true;
    }

    /// <summary>Spawns daytime street townsfolk around the player inside an active loaded city.</summary>
    public void SpawnSavedCityTownsfolk(Vec2i mapSize) => townsfolkSpawner.SpawnCityTownsfolk(15, mapSize);

    /// <summary>Rebuilds city directory metadata and missing WILD001..004 blocks without advancing session RNG.</summary>
    public void RestoreSavedCityContext(int provinceIndex, int locationId, InfDescriptor? inf, Vec2i mapSize)
    {
        var loc = locBuilder.BuildCityLocation(provinceIndex, locationId, session.Geography.Weather.ClimateCode);
        directory.PopulateCityInfo(loc, inf);

        if (!session.State.Archive.WorkingFiles.ContainsKey("WILD001"))
            directory.ExportCityWildernessBlocks(mapSize);
    }

    private void ApplyBaseTemplate(MifMap baseMif, Vec2i mapSize, InfDescriptor? inf)
    {
        grid.Reset(mapSize, ArenaAreaKind.City, inf);

        if (baseMif.Levels.Count == 0)
            return;

        var baseLevel = baseMif.Levels[0];
        CityPlanRules.CopyBasePlane(baseLevel.Floor, grid.FloorPlane, baseMif.GridSize);
        CityPlanRules.CopyBasePlane(baseLevel.Walls, grid.WallPlane, baseMif.GridSize);
        CityPlanRules.CopyBasePlane(baseLevel.Ceiling, grid.CeilingPlane, baseMif.GridSize);
        grid.Annotations.SetAnnotations(baseLevel.Locks, baseLevel.Triggers, baseLevel.Targets, baseLevel.Lights);
    }

    private void UpdateSaveMetadata(string infName, Vec2i mapSize)
    {
        var meta = session.State.Save.Meta;
        meta.SavedInfName = infName;
        meta.SavedMapSize = mapSize;
        meta.SavedMapFlags = MapFlagOutdoors | MapFlagFullDaylight;
        meta.SavedLevelFlags = 0;
    }

    private void PlacePlayerInCity(MifMap baseMif)
    {
        if (session.Geography.Outdoor.Position.X != 0)
        {
            var outPos = session.Geography.Outdoor.Position;
            session.Geography.Outdoor.Position = default;
            motor.Place(
                new(outPos.X, outPos.Y, LevelPlayerMotor.StandingEyeHeight),
                session.Geography.Outdoor.Heading & 0x1FF);
            return;
        }

        var startX = baseMif.StartPoints.Count > 0 && baseMif.StartPoints[0].X > 0 ? baseMif.StartPoints[0].X : 64 * 128;
        var startY = baseMif.StartPoints.Count > 0 && baseMif.StartPoints[0].Y > 0 ? baseMif.StartPoints[0].Y : 64 * 128;
        motor.Place(
            new(startX, startY, LevelPlayerMotor.StandingEyeHeight),
            ChooseOpenCityHeading(startX >> 7, startY >> 7));
    }

    private void StampProceduralCityBlocks(CityLocationInfo loc)
    {
        var dim = loc.Identity.GridDimension;
        var cellCount = dim * dim;
        var worldTables = session.Content.Catalog.Tables.World;
        Span<byte> plan = stackalloc byte[CityPlanRules.CityPlanCells];
        CityPlanRules.ReserveCityBlocks(plan, loc.Template.ReserveListIndex, worldTables);

        for (var idx = 0; idx < cellCount; idx++)
        {
            if (plan[idx] != 1)
                plan[idx] = 0;
        }

        var cityRng = ArenaRng.FromSeed(CityLocationRules.ComputeCityPlanSeed(loc.Coords.LocalMapPosition));

        if (!CityPlanRules.PopulatePlanCells(plan, cellCount, worldTables.CityBlockFillTable, cityRng))
            return;

        var startTile = loc.Template.BlockStartTile;

        for (var row = 0; row < dim; row++)
        {
            for (var col = 0; col < dim; col++)
            {
                var blockName = CityPlanRules.SelectCityBlockName(plan[row * dim + col], worldTables, cityRng);

                if (blockName != null)
                {
                    var dstX = startTile.X + col * CityPlanRules.CityBlockDim;
                    var dstY = startTile.Y + row * CityPlanRules.CityBlockDim;
                    MergeCityBlock(dstX, dstY, blockName);
                }
            }
        }
    }

    private void MergeCityBlock(int dstX0, int dstY0, string blockName)
    {
        if (!session.Content.Archive.TryReadAllBytes(blockName, out var bytes))
            return;

        var block = MifMap.Parse(bytes);

        if (block.Levels.Count == 0)
            return;

        var lvl = block.Levels[0];
        MergeCityBlockPlanes(dstX0, dstY0, block.GridSize, lvl);
        MergeCityBlockAnnotations(dstX0, dstY0, lvl);
    }

    private void MergeCityBlockPlanes(int dstX0, int dstY0, Vec2i blockGridSize, MifLevel lvl)
    {
        var bw = Math.Min(CityPlanRules.CityBlockDim, blockGridSize.X);
        var bh = Math.Min(CityPlanRules.CityBlockDim, blockGridSize.Y);

        for (var y = 0; y < bh && dstY0 + y < LevelVoxelGrid.GridDim; y++)
        {
            for (var x = 0; x < bw && dstX0 + x < LevelVoxelGrid.GridDim; x++)
            {
                var srcIdx = y * blockGridSize.X + x;
                var dstIdx = ((dstY0 + y) << 7) | (dstX0 + x);

                if (srcIdx < lvl.Floor.Length)
                {
                    var floorWord = lvl.Floor[srcIdx];
                    grid.FloorPlane[dstIdx] = floorWord is FloorRemapChasmA or FloorRemapChasmB ? FloorRemapWater : floorWord;
                }

                if (srcIdx < lvl.Walls.Length)
                    grid.WallPlane[dstIdx] = lvl.Walls[srcIdx];

                if (srcIdx < lvl.Ceiling.Length)
                    grid.CeilingPlane[dstIdx] = lvl.Ceiling[srcIdx];
            }
        }
    }

    private void MergeCityBlockAnnotations(int dstX0, int dstY0, MifLevel lvl)
    {
        for (var i = 0; i < lvl.Locks.Count; i++)
        {
            var lk = lvl.Locks[i];
            var lx = dstX0 + lk.X;
            var ly = dstY0 + lk.Y;

            if (grid.InBounds(lx, ly))
                grid.Annotations.Locks[new(lx, ly)] = lk.LockLevel;
        }

        for (var i = 0; i < lvl.Triggers.Count; i++)
        {
            var tr = lvl.Triggers[i];
            var tx = dstX0 + tr.X;
            var ty = dstY0 + tr.Y;

            if (grid.InBounds(tx, ty))
                grid.Annotations.Triggers.Add(new(tx, ty, tr.TextIndex, tr.SoundIndex));
        }

        for (var i = 0; i < lvl.Lights.Count; i++)
        {
            var lt = lvl.Lights[i];
            var lx = lt.X + (dstX0 << 7);
            var ly = lt.Y + (dstY0 << 7);

            if ((uint)lx < WorldMaxUnits && (uint)ly < WorldMaxUnits)
                grid.Annotations.StaticLights.Add(new(lx, ly, lt.Radius));
        }
    }

    private int ChooseOpenCityHeading(int tx, int ty)
    {
        ReadOnlySpan<(int Heading, int Dx, int Dy)> dirs = [(0, 0, 1), (256, 0, -1), (128, 1, 0), (384, -1, 0)];
        var bestHeading = 0;
        var bestClear = -1;

        for (var d = 0; d < dirs.Length; d++)
        {
            var clear = 0;

            for (var step = 1; step <= 8; step++)
            {
                if (grid.IsTileBlocked(tx + dirs[d].Dx * step, ty + dirs[d].Dy * step, 0))
                    break;

                clear++;
            }

            if (clear > bestClear)
            {
                bestClear = clear;
                bestHeading = dirs[d].Heading;
            }
        }

        return bestHeading;
    }
}
