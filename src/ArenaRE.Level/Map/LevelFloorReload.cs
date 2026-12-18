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

        ApplyMifFloorToGrid(mif, mifLevel, inf, null);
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

        ApplyMifFloorToGrid(mif, mifLevel, inf, prevTargets);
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

    private void ApplyMifFloorToGrid(MifMap mif, MifLevel mifLevel, InfDescriptor? inf, List<Vec2i>? fallbackTargets)
    {
        grid.Reset(mif.GridSize, descriptor.AreaKind, inf);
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
