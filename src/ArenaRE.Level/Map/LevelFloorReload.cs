namespace ArenaRE;

/// <summary>Loads hand-crafted MIF floors, procedural dungeon floors, and in-place stair floor reloads.</summary>
[Level]
public class LevelFloorReload(
    AppArenaContent content,
    WorldSession session,
    WorldFloorHistory floorHistory,
    LevelDescriptor descriptor,
    LevelVoxelGrid grid,
    DungeonGenerator dungeonGen,
    LevelEntSpawner entSpawner,
    LevelStartPlacer startPlacer)
{
    /// <summary>Finalizes a newly generated procedural city or wilderness area by recording history and spawning Ents.</summary>
    public void FinalizeSpecialArea()
    {
        ClearQuestFlatPlacedFlag();
        RecordLoadedFloor(descriptor.MifName, descriptor.FloorIndex);
        entSpawner.SpawnLevelEnts(grid.Meta.Inf, true);
    }

    /// <summary>Attempts to generate a procedural dungeon floor and populate its Ents and treasure piles.</summary>
    public bool TryLoadProceduralDungeon(string effectiveMifName)
    {
        var (_, arrivalDir, _) = floorHistory.InspectPreviousFloor(
            descriptor.AreaKind,
            effectiveMifName,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            descriptor.FloorIndex);

        if (!dungeonGen.TryGenerateDungeon(arrivalDir))
            return false;

        session.Geography.Weather.ConsumePreLevelWeatherDropInitRng(session.Rng);
        session.Geography.Weather.ConsumePreLevelWeatherDropInitRng(session.Rng);
        LoadOrInitLevelStates();
        ApplyProceduralDungeonQuestPlacement();
        RecordLoadedFloor(effectiveMifName, session.Geography.Place.CurrentFloorLevel);
        entSpawner.SpawnLevelEnts(grid.Meta.Inf, true);
        entSpawner.GenerateTreasurePiles();
        return true;
    }

    /// <summary>Loads a hand-crafted .MIF template level into <see cref="LevelVoxelGrid"/> and spawns Ents.</summary>
    public bool LoadHandCraftedMif(string mifName, out string loadedName, out int floorIdx, out string infName)
    {
        loadedName = mifName;
        floorIdx = 0;
        infName = string.Empty;

        if (!TryReadMif(ref loadedName, out var mif))
            return false;

        var (isSameLocation, arrivalDirection, previousTile) = floorHistory.InspectPreviousFloor(
            descriptor.AreaKind,
            loadedName,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            descriptor.FloorIndex);

        floorIdx = LevelFloorPopulationRules.ResolveInitialFloorIndex(mif, descriptor.FloorIndex, isSameLocation);
        session.Geography.Place.CurrentFloorLevel = floorIdx;

        var mifLevel = mif.Levels[floorIdx];
        infName = ResolveLevelInfName(mifLevel);
        var inf = TryLoadInf(infName);

        ApplyMifFloorToGrid(mif, mifLevel, inf, null, false);
        session.Geography.Weather.ConsumePreLevelWeatherDropInitRng(session.Rng);
        session.Geography.Weather.ConsumePreLevelWeatherDropInitRng(session.Rng);
        PopulateCryptCreaturesIfNeeded(inf);
        LoadOrInitLevelStates();
        ClearQuestFlatPlacedFlag();
        var rulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        LevelFloorPopulationRules.PromotePalaceQueenFlats(
            descriptor.AreaKind, session.Geography.Place.BuildingKind, rulerSeed, grid.WallPlane);
        session.State.Save.Meta.SavedInfName = infName;
        session.State.Save.Meta.SavedMapSize = mif.GridSize;

        startPlacer.PlaceAfterMifLoad(mif, inf, floorIdx, arrivalDirection, previousTile);
        RecordLoadedFloor(loadedName, floorIdx);
        entSpawner.SpawnLevelEnts(inf, true);

        if (descriptor.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.Interior)
            entSpawner.GenerateTreasurePiles();

        startPlacer.RevealAutomapAtPlayer();
        return true;
    }

    /// <summary>Reloads a hand-crafted or procedural dungeon floor in-place during stair transitions.</summary>
    public bool ReloadFloorInPlace(
        int targetFloor,
        out string loadedName,
        out string loadedInfName)
    {
        var previousInf = grid.Meta.Inf;
        loadedName = string.Empty;
        loadedInfName = string.Empty;

        if (!content.IsLoaded)
            return false;

        SaveCurrentLevelStates();
        var effectiveMifName = ResolveEffectiveMifName(
            string.IsNullOrWhiteSpace(session.Geography.Location.ActiveMifName)
                ? descriptor.MifName
                : session.Geography.Location.ActiveMifName);
        loadedName = effectiveMifName;

        var useProcedural = descriptor.AreaKind == ArenaAreaKind.Dungeon
            && (DungeonLocationRules.IsProceduralDungeonMarker(effectiveMifName) || !content.Archive.Contains(effectiveMifName));

        if (useProcedural)
            return ReloadProceduralFloorInPlace(effectiveMifName, targetFloor);

        return ReloadHandCraftedFloorInPlace(effectiveMifName, targetFloor, previousInf, out loadedInfName);
    }

    /// <summary>Resolves Main Quest dungeon MIF overrides for procedural markers outside the wilderness.</summary>
    public string ResolveEffectiveMifName(string rawMifName)
    {
        if (descriptor.AreaKind != ArenaAreaKind.Dungeon || !DungeonLocationRules.IsProceduralDungeonMarker(rawMifName))
            return rawMifName;

        var isWildDungeon = (session.State.Flags.GameFlags & DungeonLocationRules.GameFlagWildSeed) != 0
            || session.Geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness;

        if (!isWildDungeon
            && DungeonLocationRules.TryResolveMainQuestDungeonMif(
                session.ActiveCityData,
                descriptor.ProvinceIndex,
                descriptor.LocationId,
                content.Catalog.Tables.Domains.LevelSim.WorldGen.DungeonAssets,
                out var mqMifName,
                out _)
            && content.Archive.Contains(mqMifName))
        {
            return mqMifName;
        }

        return rawMifName;
    }

    /// <summary>Persists active dungeon floor locks and triggers into session working <c>STATES</c> storage.</summary>
    public void SaveCurrentLevelStates() =>
        LevelFloorPopulationRules.SaveWorkingStates(
            session.Geography.Location, session.Geography.Place, session.State.Archive.WorkingFiles, grid.Annotations);

    private bool TryReadMif(ref string loadedName, out MifMap mif)
    {
        if (!content.Archive.TryReadAllBytes(loadedName, out var mifBytes))
        {
            loadedName = WorldGeography.StartDungeonMif;

            if (!content.Archive.TryReadAllBytes(loadedName, out mifBytes))
            {
                mif = null!;
                return false;
            }
        }

        mif = MifMap.Parse(mifBytes);
        return mif.Levels.Count > 0;
    }

    private bool ReloadProceduralFloorInPlace(string effectiveMifName, int targetFloor)
    {
        entSpawner.DisposeAllFlats();

        if (!dungeonGen.TryGenerateDungeonFloorInPlace(targetFloor))
            return false;

        LoadOrInitLevelStates();
        ApplyProceduralDungeonQuestPlacement();
        grid.Meta.EffectFlatsQuarterDepth = false;
        RecordLoadedFloor(effectiveMifName, session.Geography.Place.CurrentFloorLevel);
        entSpawner.SpawnLevelEnts(grid.Meta.Inf, false);
        entSpawner.GenerateTreasurePiles();
        startPlacer.UnstickPlayerFromWallIfNeeded();
        startPlacer.RevealAutomapAtPlayer();
        return true;
    }

    private bool ReloadHandCraftedFloorInPlace(
        string effectiveMifName, int targetFloor, InfDescriptor? previousInf, out string infName)
    {
        infName = string.Empty;

        if (!content.Archive.TryReadAllBytes(effectiveMifName, out var mifBytes))
            return false;

        var mif = MifMap.Parse(mifBytes);

        if (mif.Levels.Count == 0 || (uint)targetFloor >= (uint)mif.Levels.Count)
            return false;

        entSpawner.DisposeAllFlats();
        var prevTargets = grid.Annotations.Targets.Count > 0 ? new List<Vec2i>(grid.Annotations.Targets) : null;

        session.Geography.Place.CurrentFloorLevel = targetFloor;
        var mifLevel = mif.Levels[targetFloor];
        infName = ResolveLevelInfName(mifLevel);
        var inf = TryLoadInf(infName);

        ApplyMifFloorToGrid(mif, mifLevel, inf, prevTargets, true);
        DungeonChunkStitcher.RebuildFlatLights(
            grid.FloorPlane, grid.WallPlane, mif.GridSize.X, mif.GridSize.Y, previousInf ?? inf, grid.Annotations.StaticLights);
        LoadOrInitLevelStates();
        ClearQuestFlatPlacedFlag();
        session.State.Save.Meta.SavedInfName = infName;
        session.State.Save.Meta.SavedMapSize = mif.GridSize;

        RecordLoadedFloor(effectiveMifName, targetFloor);
        entSpawner.SpawnLevelEnts(inf, false);

        if (descriptor.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.Interior)
            entSpawner.GenerateTreasurePiles();

        startPlacer.UnstickPlayerFromWallIfNeeded();
        startPlacer.RevealAutomapAtPlayer();
        return true;
    }

    private void ApplyMifFloorToGrid(
        MifMap mif, MifLevel mifLevel, InfDescriptor? inf, List<Vec2i>? fallbackTargets, bool isFloorReload)
    {
        grid.Reset(mif.GridSize, descriptor.AreaKind, inf);
        LevelFloorPopulationRules.CaptureMifRenderCarryover(
            descriptor.AreaKind, mif, mifLevel, inf, session.State.Carryover.Render, isFloorReload);

        if (isFloorReload)
            grid.Meta.EffectFlatsQuarterDepth = false;

        LevelFloorPopulationRules.CopyMifPlanes(mifLevel, mif.GridSize, grid.FloorPlane, grid.WallPlane, grid.CeilingPlane);
        grid.FillPlaneMargins();

        IReadOnlyList<Vec2i> targets = mifLevel.Targets.Count > 0
            ? mifLevel.Targets
            : (IReadOnlyList<Vec2i>?)fallbackTargets ?? [];
        grid.Annotations.SetAnnotations(mifLevel.Locks, mifLevel.Triggers, targets, mifLevel.Lights);
    }

    private void LoadOrInitLevelStates() =>
        LevelFloorPopulationRules.LoadOrInitWorkingStates(
            session.Geography.Location, session.Geography.Place, session.State.Archive.WorkingFiles, grid.Annotations);

    private void ClearQuestFlatPlacedFlag() =>
        session.State.Flags.PendingFlags =
            (ushort)(session.State.Flags.PendingFlags & ~QuestRules.PendingFlagQuestFlatPlaced);

    private void ApplyProceduralDungeonQuestPlacement()
    {
        ClearQuestFlatPlacedFlag();
        var inf = grid.Meta.Inf;
        var layout = dungeonGen.ActiveLayout;

        if (descriptor.AreaKind != ArenaAreaKind.Dungeon || inf == null || !layout.HasValue)
            return;

        Span<byte> itemFlats = stackalloc byte[WorldQuestDungeonPlacement.ItemFlatTableLength];
        LevelFloorPopulationRules.FillQuestItemFlats(inf, itemFlats);
        var targetCoords = LevelFloorPopulationRules.PackTargetCoords(grid.Annotations.Targets);
        var targetCount = targetCoords.Length;
        var placement = new WorldQuestDungeonPlacement(content, session.Quests);
        var result = placement.OnLevelEnteredQuests(
            descriptor.AreaKind,
            session.Geography.Location.LocationKind,
            descriptor.ProvinceIndex,
            (byte)(descriptor.LocationId & 0xFF),
            session.Geography.Place.CurrentFloorLevel,
            layout.Value.LevelCount,
            session.State.Flags.GameFlags,
            targetCoords,
            ref targetCount,
            itemFlats,
            grid.WallPlane,
            grid.FloorPlane,
            grid.Meta.MapSize.X,
            grid.Meta.MapSize.Y,
            ref session.State.Flags.PendingFlags);

        if (result.PlacedArtifactChest || result.PlacedSideQuestFlats)
            grid.Annotations.SetTargets(LevelFloorPopulationRules.UnpackTargetCoords(targetCoords, targetCount));
    }

    private void PopulateCryptCreaturesIfNeeded(InfDescriptor? inf)
    {
        if (!content.IsLoaded)
            return;

        LevelFloorPopulationRules.PopulateCryptCreatures(
            descriptor.AreaKind,
            session.Geography.Location,
            session.Geography.Place,
            session.Geography.Outdoor,
            session.State.Flags.GameFlags,
            inf,
            content.Catalog.Tables.Domains.LevelSim.WorldGen.CryptSpawnTable,
            grid.Annotations.Targets,
            session.Rng,
            grid.WallPlane);
    }

    private void RecordLoadedFloor(string mifName, int floorIdx) => floorHistory.RecordLoadedFloor(
        descriptor.AreaKind,
        mifName,
        descriptor.ProvinceIndex,
        descriptor.LocationId,
        descriptor.Seed,
        floorIdx);

    private string ResolveLevelInfName(MifLevel mifLevel) =>
        string.IsNullOrWhiteSpace(mifLevel.InfoFileName) && descriptor.AreaKind == ArenaAreaKind.Dungeon
            ? DungeonLocationRules.GetDungeonInfoFileName(content.Catalog.Tables.Domains.LevelSim.WorldGen.DungeonAssets)
            : mifLevel.InfoFileName;

    private InfDescriptor? TryLoadInf(string? infName)
    {
        if (string.IsNullOrWhiteSpace(infName) || !content.Archive.TryReadAllBytes(infName, out var infBytes))
            return null;

        return InfDescriptor.Parse(infBytes, ResolveArchiveEntrySize);
    }

    private int ResolveArchiveEntrySize(string assetName) =>
        content.Archive.TryGetEntrySize(assetName, out var size) ? size : -1;
}
