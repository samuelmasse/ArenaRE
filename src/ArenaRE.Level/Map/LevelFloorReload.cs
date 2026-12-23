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
        floorHistory.RecordLoadedFloor(
            descriptor.AreaKind,
            descriptor.MifName,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            descriptor.FloorIndex);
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
        floorHistory.RecordLoadedFloor(
            descriptor.AreaKind,
            effectiveMifName,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            session.Geography.Place.CurrentFloorLevel);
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

        floorIdx = ResolveInitialFloorIndex(mif, isSameLocation);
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
        PromotePalaceQueenFlatsIfNeeded();
        session.State.Save.Meta.SavedInfName = infName;
        session.State.Save.Meta.SavedMapSize = mif.GridSize;

        startPlacer.PlaceAfterMifLoad(mif, inf, floorIdx, arrivalDirection, previousTile);
        floorHistory.RecordLoadedFloor(
            descriptor.AreaKind,
            loadedName,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            floorIdx);
        entSpawner.SpawnLevelEnts(inf, true);

        if (descriptor.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.Interior)
            entSpawner.GenerateTreasurePiles();

        startPlacer.RevealAutomapAtPlayer();
        return true;
    }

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

    /// <summary>Reloads a hand-crafted or procedural dungeon floor in-place during stair transitions.</summary>
    public bool ReloadFloorInPlace(
        int targetFloor,
        out InfDescriptor? previousInf,
        out string loadedName,
        out string loadedInfName)
    {
        previousInf = grid.Meta.Inf;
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

        return ReloadHandCraftedFloorInPlace(effectiveMifName, targetFloor, out loadedInfName);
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

    private bool ReloadProceduralFloorInPlace(string effectiveMifName, int targetFloor)
    {
        entSpawner.DisposeAllFlats();

        if (!dungeonGen.TryGenerateDungeonFloorInPlace(targetFloor))
            return false;

        LoadOrInitLevelStates();
        ApplyProceduralDungeonQuestPlacement();
        grid.Meta.EffectFlatsQuarterDepth = false;
        floorHistory.RecordLoadedFloor(
            descriptor.AreaKind,
            effectiveMifName,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            session.Geography.Place.CurrentFloorLevel);
        entSpawner.SpawnLevelEnts(grid.Meta.Inf, false);
        entSpawner.GenerateTreasurePiles();
        startPlacer.UnstickPlayerFromWallIfNeeded();
        startPlacer.RevealAutomapAtPlayer();
        return true;
    }

    private bool ReloadHandCraftedFloorInPlace(string effectiveMifName, int targetFloor, out string infName)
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
        LoadOrInitLevelStates();
        ClearQuestFlatPlacedFlag();
        session.State.Save.Meta.SavedInfName = infName;
        session.State.Save.Meta.SavedMapSize = mif.GridSize;

        floorHistory.RecordLoadedFloor(
            descriptor.AreaKind,
            effectiveMifName,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            targetFloor);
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

        if (descriptor.AreaKind == ArenaAreaKind.City)
            session.State.Carryover.Render.LastLoadedMonsterSpriteTypeId = 0;

        if (!isFloorReload)
        {
            var treeTail = mifLevel.LastLzhufTreeTail.Length > 0 ? mifLevel.LastLzhufTreeTail : mif.LastLzhufTreeTail;

            if (treeTail.Length > 0 && descriptor.AreaKind != ArenaAreaKind.City)
                session.State.Carryover.Render.CaptureScratchArmorWindow(treeTail, 0);
        }

        if (inf != null && descriptor.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.Interior or ArenaAreaKind.StartDungeon)
            session.State.Carryover.Render.CaptureSkyPageTextResidue(inf.BuildPackedTextBytes());

        if (isFloorReload)
            grid.Meta.EffectFlatsQuarterDepth = false;
        CopyPlane(mifLevel.Floor, grid.FloorPlane, mif.GridSize);
        CopyPlane(mifLevel.Walls, grid.WallPlane, mif.GridSize);
        CopyPlane(mifLevel.Ceiling, grid.CeilingPlane, mif.GridSize);
        grid.FillPlaneMargins();

        IReadOnlyList<Vec2i> targets = mifLevel.Targets.Count > 0
            ? mifLevel.Targets
            : (IReadOnlyList<Vec2i>?)fallbackTargets ?? [];
        grid.Annotations.SetAnnotations(mifLevel.Locks, mifLevel.Triggers, targets, mifLevel.Lights);
    }

    /// <summary>Persists active dungeon floor locks and triggers into session working <c>STATES</c> storage.</summary>
    public void SaveCurrentLevelStates()
    {
        var geo = session.Geography;

        if (!DosCompanionCodec.IsStatesKept(geo.Location.LocationKind, geo.Location.LocationId))
            return;

        var workingFiles = session.State.Archive.WorkingFiles;

        if (!workingFiles.TryGetValue("STATES", out var statesBuf) || statesBuf.Length < DosSaveCodec.StatesFileBytes)
        {
            statesBuf = new byte[DosSaveCodec.StatesFileBytes];
            workingFiles["STATES"] = statesBuf;
        }

        var recIdx = DosCompanionCodec.ComputeStatesRecordIndex(
            geo.Location.ProvinceIndex,
            geo.Location.LocationId,
            geo.Place.CurrentFloorLevel);
        DosCompanionCodec.WriteStatesRecord(
            statesBuf,
            recIdx,
            grid.Annotations.BuildPersistedTriggers(),
            grid.Annotations.BuildPersistedLocks());
    }

    private void LoadOrInitLevelStates()
    {
        var geo = session.Geography;

        if (!DosCompanionCodec.IsStatesKept(geo.Location.LocationKind, geo.Location.LocationId))
            return;

        var workingFiles = session.State.Archive.WorkingFiles;
        var recIdx = DosCompanionCodec.ComputeStatesRecordIndex(
            geo.Location.ProvinceIndex,
            geo.Location.LocationId,
            geo.Place.CurrentFloorLevel);
        var offset = recIdx * DosSaveCodec.StatesRecordBytes;

        if (workingFiles.TryGetValue("STATES", out var statesBuf)
            && recIdx >= 0
            && offset + DosSaveCodec.StatesRecordBytes <= statesBuf.Length
            && statesBuf[offset] != 0)
        {
            var saved = DosCompanionCodec.ReadStatesRecord(statesBuf, recIdx);
            grid.Annotations.ApplyPersistedStates(saved.Locks, saved.Triggers);
            return;
        }

        SaveCurrentLevelStates();
    }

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
        itemFlats.Fill(WorldQuestDungeonPlacement.UnsetFlatSentinel);

        foreach (var (itemId, flatIdx) in inf.ItemFlats)
        {
            if ((uint)itemId < (uint)itemFlats.Length)
                itemFlats[itemId] = (byte)flatIdx;
        }

        var targets = grid.Annotations.Targets;
        var targetCount = targets.Count;
        ushort[] targetCoords = targetCount > 0 ? new ushort[targetCount] : [];

        for (var i = 0; i < targetCount; i++)
            targetCoords[i] = (ushort)(((targets[i].Y & 0xFF) << 8) | (targets[i].X & 0xFF));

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

        if (!result.PlacedArtifactChest && !result.PlacedSideQuestFlats)
            return;

        var updatedTargets = new Vec2i[targetCount];

        for (var i = 0; i < targetCount; i++)
            updatedTargets[i] = new(targetCoords[i] & 0xFF, targetCoords[i] >> 8);

        grid.Annotations.SetTargets(updatedTargets);
    }

    private void PopulateCryptCreaturesIfNeeded(InfDescriptor? inf)
    {
        if (descriptor.AreaKind != ArenaAreaKind.Interior
            || session.Geography.Place.BuildingKind != WorldGeography.BuildingKindCrypt
            || inf == null
            || !content.IsLoaded)
        {
            return;
        }

        var cryptTable = content.Catalog.Tables.Domains.LevelSim.WorldGen.CryptSpawnTable;
        var targets = grid.Annotations.Targets;

        if (cryptTable.Length < 2 || targets.Count == 0)
            return;

        var geo = session.Geography;
        var wildFineX = geo.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geo.Outdoor.Position.X : 0;
        var wildFineY = geo.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geo.Outdoor.Position.Y : 0;
        var automapKey = DosAutomapCodec.ComputeAutomapKey(
            false,
            (int)grid.Meta.AreaKind,
            false,
            geo.Location.LocationKind,
            geo.Location.ProvinceIndex,
            geo.Location.LocationId,
            geo.Place.CurrentFloorLevel,
            (session.State.Flags.GameFlags & 0x4000) != 0,
            geo.Outdoor.WildBlockOrigin.X,
            geo.Outdoor.WildBlockOrigin.Y,
            wildFineX,
            wildFineY);

        var entryIdx = ArenaRng.FromSeed(automapKey).Range(0, cryptTable.Length / 2);
        var rawCount = cryptTable[entryIdx * 2];
        var kindIdx = (byte)(cryptTable[entryIdx * 2 + 1] - 1);

        if (!inf.ItemFlats.TryGetValue(32 + kindIdx, out var flatId))
            return;

        var hasValid = false;

        for (var i = 0; i < targets.Count; i++)
        {
            if (targets[i].X != 0xFF || targets[i].Y != 0xFF)
            {
                hasValid = true;
                break;
            }
        }

        if (!hasValid)
            return;

        var rng = session.Rng;
        var iterations = rawCount == 0 ? 0x10000 : rawCount;
        var mapWord = (ushort)(0x8200 | (flatId & 0xFF));

        for (var step = 0; step < iterations; step++)
        {
            var cycle = new LootRngCycleDetector(rng);

            while (true)
            {
                var pt = targets[rng.Range(0, targets.Count)];

                if (pt.X != 0xFF || pt.Y != 0xFF)
                {
                    if ((uint)pt.X < LevelVoxelGrid.GridDim && (uint)pt.Y < LevelVoxelGrid.GridDim)
                        grid.WallPlane[(pt.Y << 7) | pt.X] = mapWord;

                    break;
                }

                if (cycle.CheckCycled(rng))
                    return;
            }
        }
    }

    private void PromotePalaceQueenFlatsIfNeeded()
    {
        var rulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;

        if (descriptor.AreaKind != ArenaAreaKind.Interior
            || session.Geography.Place.BuildingKind != WorldGeography.BuildingKindPalace
            || !ArenaSprintfFormatter.IsRulerFemale((byte)(rulerSeed & 0xFFu)))
        {
            return;
        }

        var wall = grid.WallPlane;

        for (var i = 0; i < wall.Length; i++)
        {
            var w = wall[i];

            if ((w >> 12) == 0x8 && (w & 0x00FF) == 0)
                wall[i] = (ushort)((w & 0xFF00) | 1);
        }
    }

    private int ResolveInitialFloorIndex(MifMap mif, bool isSameLocation)
    {
        if (!isSameLocation
            && descriptor.FloorIndex == 0
            && mif.StartingLevelIndex > 0
            && mif.StartingLevelIndex < mif.Levels.Count)
        {
            return mif.StartingLevelIndex;
        }

        return Math.Clamp(descriptor.FloorIndex, 0, mif.Levels.Count - 1);
    }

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

    private static void CopyPlane(ushort[] src, ushort[] dst, Vec2i size)
    {
        if (src.Length == 0)
            return;

        var maxY = Math.Min(size.Y, LevelVoxelGrid.GridDim);
        var maxX = Math.Min(size.X, LevelVoxelGrid.GridDim);

        for (var y = 0; y < maxY; y++)
        {
            var srcOff = y * size.X;

            if (srcOff + maxX > src.Length)
                break;

            src.AsSpan(srcOff, maxX).CopyTo(dst.AsSpan(y << 7, maxX));
        }
    }
}
