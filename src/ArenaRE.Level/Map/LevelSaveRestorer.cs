namespace ArenaRE;

/// <summary>Restores a pending DOS save snapshot into <see cref="LevelVoxelGrid"/>, automap records, player pose, loot, and Ents.</summary>
[Level]
public class LevelSaveRestorer(
    Log log,
    AppArenaContent content,
    WorldSession session,
    LevelDescriptor descriptor,
    LevelVoxelGrid grid,
    LevelEntSpawner entSpawner,
    LevelStartPlacer startPlacer,
    LevelSaveWorldRestorer worldRestorer)
{
    private const ushort MapFlagOutdoors = 0b0000_0000_0000_0100;

    /// <summary>Restores the pending save snapshot into voxel planes, annotations, automap, player pose, loot, and Ents.</summary>
    public void RestorePendingSave(DosSaveSnapshot snap)
    {
        var candidateMif = ResolveCandidateMif();
        TryLoadTemplateMif(candidateMif, out var mif, out var mifLevel);
        var infName = ResolveSavedInfName(mifLevel);
        var inf = TryLoadInf(infName);
        var mapSize = ResolveSavedMapSize(mif);
        var isOutdoors = IsSavedOutdoors();

        grid.Reset(mapSize, descriptor.AreaKind, inf);

        if (session.State.Carryover.PreserveClassicInGameLoadQuirks
            && session.State.Carryover.PreviousAreaCeilingHeight > 0
            && (inf == null || inf.Metadata.CeilingTextureId < 0))
        {
            grid.Meta.SetCeilingHeight(session.State.Carryover.PreviousAreaCeilingHeight);
        }

        grid.Meta.IsLoadedFromSave = true;
        grid.Meta.IsProceduralDungeon = descriptor.AreaKind == ArenaAreaKind.Dungeon
            && DungeonLocationRules.IsProceduralDungeonMarker(candidateMif);
        CopyPlaneSlice(snap.Planes.FloorPlane, grid.FloorPlane);
        CopyPlaneSlice(snap.Planes.WallPlane, grid.WallPlane);

        if (isOutdoors)
            CopyPlaneSlice(snap.Planes.CeilingPlane, grid.CeilingPlane);

        grid.FillPlaneMargins();
        var hasSavedLights = snap.Blocks.EngineLevelState.Length >= DosSaveCodec.EngineLevelStateBytes
            || session.State.Save.Extras.SavedLights.Count > 0;
        RestoreAnnotations(mifLevel, mapSize, inf, hasSavedLights);
        RestoreSavedAutomap();
        startPlacer.PlaceFromSavedState(snap.Blocks.EngineLevelState, mif);

        session.State.Save.Meta.SavedInfName = infName;
        session.State.Save.Meta.SavedMapSize = mapSize;
        session.State.Save.Buffers.PendingLoadedSave = null;

        worldRestorer.RestoreAreaContext(inf, mapSize);
        worldRestorer.RestoreFloorPiles(snap);
        entSpawner.SpawnLevelEnts(inf, !hasSavedLights);
        worldRestorer.FinalizeRestoredEnts(snap, candidateMif, mapSize);
        startPlacer.RevealAutomapAtPlayer();

        var locks = grid.Annotations.Locks.Count;
        var triggers = grid.Annotations.Triggers.Count;
        log.Info(
            $"Restored DOS save level '{candidateMif}' floor {descriptor.FloorIndex} " +
            $"({mapSize.X}x{mapSize.Y}, INF='{infName}', locks={locks}, triggers={triggers}).");
    }

    private void RestoreAnnotations(MifLevel? mifLevel, Vec2i mapSize, InfDescriptor? inf, bool hasEngineState)
    {
        var rebuiltLights = new List<MifLight>();

        if (hasEngineState || session.State.Save.Extras.SavedLights.Count > 0)
        {
            rebuiltLights.AddRange(session.State.Save.Extras.SavedLights);
        }
        else
        {
            DungeonChunkStitcher.RebuildFlatLights(grid.FloorPlane, grid.WallPlane, mapSize.X, mapSize.Y, inf, rebuiltLights);

            if (rebuiltLights.Count == 0 && mifLevel is { Lights.Count: > 0 })
                rebuiltLights.AddRange(mifLevel.Value.Lights);
        }

        var targets = session.State.Save.Extras.SavedTargets.Count > 0
            ? (IReadOnlyList<Vec2i>)session.State.Save.Extras.SavedTargets
            : mifLevel != null ? mifLevel.Value.Targets : [];
        var saveMeta = session.State.Save.Meta;
        grid.Annotations.SetAnnotations(saveMeta.SavedLocks, saveMeta.SavedTriggers, targets, rebuiltLights);
    }

    private bool IsSavedOutdoors() =>
        (session.State.Save.Meta.SavedMapFlags & MapFlagOutdoors) != 0
        || descriptor.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;

    private string ResolveCandidateMif()
    {
        var candidateMif = descriptor.MifName;

        if (descriptor.AreaKind == ArenaAreaKind.Dungeon
            && DungeonLocationRules.IsProceduralDungeonMarker(candidateMif)
            && (session.State.Flags.GameFlags & DungeonLocationRules.GameFlagWildSeed) == 0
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

        return candidateMif;
    }

    private void TryLoadTemplateMif(string candidateMif, out MifMap? mif, out MifLevel? mifLevel)
    {
        mif = null;
        mifLevel = null;

        if (string.IsNullOrWhiteSpace(candidateMif)
            || candidateMif.Equals("#", StringComparison.Ordinal)
            || candidateMif.Equals("RANDOM1.MIF", StringComparison.OrdinalIgnoreCase)
            || !content.Archive.TryReadAllBytes(candidateMif, out var mifBytes))
        {
            return;
        }

        mif = MifMap.Parse(mifBytes);

        if (mif.Levels.Count > 0)
            mifLevel = mif.Levels[Math.Clamp(descriptor.FloorIndex, 0, mif.Levels.Count - 1)];
    }

    private Vec2i ResolveSavedMapSize(MifMap? mif)
    {
        var saved = session.State.Save.Meta.SavedMapSize;

        if (saved.X > 0 && saved.Y > 0)
            return new(Math.Clamp(saved.X, 1, LevelVoxelGrid.GridDim), Math.Clamp(saved.Y, 1, LevelVoxelGrid.GridDim));

        return mif != null && mif.GridSize.X > 0 && mif.GridSize.Y > 0
            ? mif.GridSize
            : new(LevelVoxelGrid.GridDim, LevelVoxelGrid.GridDim);
    }

    private string ResolveSavedInfName(MifLevel? mifLevel)
    {
        if (!string.IsNullOrWhiteSpace(session.State.Save.Meta.SavedInfName)
            && content.Archive.Contains(session.State.Save.Meta.SavedInfName))
        {
            return session.State.Save.Meta.SavedInfName;
        }

        if (mifLevel != null && !string.IsNullOrWhiteSpace(mifLevel.Value.InfoFileName))
            return mifLevel.Value.InfoFileName;

        return descriptor.AreaKind switch
        {
            ArenaAreaKind.City => MainQuestCatalog.GetCityInfName(descriptor.ProvinceIndex, session.Geography.CurrentWeather),
            ArenaAreaKind.Wilderness => MainQuestCatalog.GetWildInfName(descriptor.ProvinceIndex, session.Geography.CurrentWeather),
            ArenaAreaKind.Dungeon => DungeonLocationRules.GetDungeonInfoFileName(
                content.Catalog.Tables.Domains.LevelSim.WorldGen.DungeonAssets),
            ArenaAreaKind.StartDungeon => "START.INF",
            _ => session.State.Save.Meta.SavedInfName,
        };
    }

    private void RestoreSavedAutomap()
    {
        if (session.State.Archive.AutomapRecords.Count == 0)
            return;

        var geo = session.Geography;
        var isOutdoors = IsSavedOutdoors();
        var wildFineX = geo.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geo.Outdoor.Position.X : 0;
        var wildFineY = geo.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geo.Outdoor.Position.Y : 0;
        var key = DosAutomapCodec.ComputeAutomapKey(
            descriptor.AreaKind == ArenaAreaKind.StartDungeon,
            (int)descriptor.AreaKind,
            isOutdoors,
            geo.Location.LocationKind,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.FloorIndex,
            (session.State.Flags.GameFlags & DungeonLocationRules.GameFlagLargeGrid) != 0,
            geo.Outdoor.WildBlockOrigin.X,
            geo.Outdoor.WildBlockOrigin.Y,
            wildFineX,
            wildFineY);

        for (var i = 0; i < session.State.Archive.AutomapRecords.Count; i++)
        {
            var rec = session.State.Archive.AutomapRecords[i];

            if (rec.LocationKey != key)
                continue;

            rec.Seen.AsSpan(0, Math.Min(rec.Seen.Length, grid.AutomapSeen.Length)).CopyTo(grid.AutomapSeen);
            grid.Annotations.AutomapNotes.Clear();

            foreach (var (tile, noteText) in rec.Notes)
                grid.Annotations.AutomapNotes[tile] = noteText;

            return;
        }
    }

    private InfDescriptor? TryLoadInf(string? infName)
    {
        if (string.IsNullOrWhiteSpace(infName) || !content.Archive.TryReadAllBytes(infName, out var infBytes))
            return null;

        return InfDescriptor.Parse(infBytes, ResolveArchiveEntrySize);
    }

    private int ResolveArchiveEntrySize(string assetName) =>
        content.Archive.TryGetEntrySize(assetName, out var size) ? size : -1;

    private static void CopyPlaneSlice(ushort[] src, ushort[] dst) =>
        src.AsSpan(0, Math.Min(src.Length, dst.Length)).CopyTo(dst);
}
