namespace ArenaRE;

/// <summary>Pure floor plane copying, working STATES persistence, crypt creature stamping, and palace flat promotion rules.</summary>
public static class LevelFloorPopulationRules
{
    /// <summary>Resolves the initial floor index when loading a hand-crafted MIF level.</summary>
    public static int ResolveInitialFloorIndex(MifMap mif, int requestedFloorIndex, bool isSameLocation)
    {
        if (!isSameLocation
            && requestedFloorIndex == 0
            && mif.StartingLevelIndex > 0
            && mif.StartingLevelIndex < mif.Levels.Count)
        {
            return mif.StartingLevelIndex;
        }

        return Math.Clamp(requestedFloorIndex, 0, mif.Levels.Count - 1);
    }

    /// <summary>Captures MIF LZHUF scratch-armor and INF sky-page text carryover residues for DOS parity.</summary>
    public static void CaptureMifRenderCarryover(
        ArenaAreaKind areaKind,
        MifMap mif,
        MifLevel mifLevel,
        InfDescriptor? inf,
        WorldRenderCarryover renderCarry,
        bool isFloorReload)
    {
        if (areaKind == ArenaAreaKind.City)
            renderCarry.LastLoadedMonsterSpriteTypeId = 0;

        if (!isFloorReload)
        {
            var treeTail = mifLevel.LastLzhufTreeTail.Length > 0 ? mifLevel.LastLzhufTreeTail : mif.LastLzhufTreeTail;

            if (treeTail.Length > 0 && areaKind != ArenaAreaKind.City)
                renderCarry.CaptureScratchArmorWindow(treeTail, 0);
        }

        if (inf != null && areaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.Interior or ArenaAreaKind.StartDungeon)
            renderCarry.CaptureSkyPageTextResidue(inf.BuildPackedTextBytes());
    }

    /// <summary>Copies floor, wall, and ceiling MIF planes into the 128x128 voxel grid planes.</summary>
    public static void CopyMifPlanes(
        MifLevel mifLevel, Vec2i gridSize, ushort[] floorPlane, ushort[] wallPlane, ushort[] ceilingPlane)
    {
        CopyPlane(mifLevel.Floor, floorPlane, gridSize);
        CopyPlane(mifLevel.Walls, wallPlane, gridSize);
        CopyPlane(mifLevel.Ceiling, ceilingPlane, gridSize);
    }

    /// <summary>Persists active dungeon floor locks and triggers into working <c>STATES</c> storage.</summary>
    public static void SaveWorkingStates(
        WorldLocationState location,
        WorldPlaceState place,
        Dictionary<string, byte[]> workingFiles,
        VoxelGridAnnotations annotations)
    {
        if (!DosCompanionCodec.IsStatesKept(location.LocationKind, location.LocationId))
            return;

        if (!workingFiles.TryGetValue("STATES", out var statesBuf) || statesBuf.Length < DosSaveCodec.StatesFileBytes)
        {
            statesBuf = new byte[DosSaveCodec.StatesFileBytes];
            workingFiles["STATES"] = statesBuf;
        }

        var recIdx = DosCompanionCodec.ComputeStatesRecordIndex(
            location.ProvinceIndex,
            location.LocationId,
            place.CurrentFloorLevel);
        DosCompanionCodec.WriteStatesRecord(
            statesBuf,
            recIdx,
            annotations.BuildPersistedTriggers(),
            annotations.BuildPersistedLocks());
    }

    /// <summary>Restores saved locks and triggers from working <c>STATES</c> storage, or initializes the record.</summary>
    public static void LoadOrInitWorkingStates(
        WorldLocationState location,
        WorldPlaceState place,
        Dictionary<string, byte[]> workingFiles,
        VoxelGridAnnotations annotations)
    {
        if (!DosCompanionCodec.IsStatesKept(location.LocationKind, location.LocationId))
            return;

        var recIdx = DosCompanionCodec.ComputeStatesRecordIndex(
            location.ProvinceIndex,
            location.LocationId,
            place.CurrentFloorLevel);
        var offset = recIdx * DosSaveCodec.StatesRecordBytes;

        if (workingFiles.TryGetValue("STATES", out var statesBuf)
            && recIdx >= 0
            && offset + DosSaveCodec.StatesRecordBytes <= statesBuf.Length
            && statesBuf[offset] != 0)
        {
            var saved = DosCompanionCodec.ReadStatesRecord(statesBuf, recIdx);
            annotations.ApplyPersistedStates(saved.Locks, saved.Triggers);
            return;
        }

        SaveWorkingStates(location, place, workingFiles, annotations);
    }

    /// <summary>Fills the item-flat lookup span from an INF descriptor for procedural quest placement.</summary>
    public static void FillQuestItemFlats(InfDescriptor inf, Span<byte> itemFlats)
    {
        itemFlats.Fill(WorldQuestDungeonPlacement.UnsetFlatSentinel);

        foreach (var (itemId, flatIdx) in inf.ItemFlats)
        {
            if ((uint)itemId < (uint)itemFlats.Length)
                itemFlats[itemId] = (byte)flatIdx;
        }
    }

    /// <summary>Packs TARG target tiles into 16-bit <c>(Y &lt;&lt; 8) | X</c> coordinates.</summary>
    public static ushort[] PackTargetCoords(IReadOnlyList<Vec2i> targets)
    {
        if (targets.Count == 0)
            return [];

        var packed = new ushort[targets.Count];

        for (var i = 0; i < targets.Count; i++)
            packed[i] = (ushort)(((targets[i].Y & 0xFF) << 8) | (targets[i].X & 0xFF));

        return packed;
    }

    /// <summary>Unpacks <paramref name="count"/> 16-bit target coordinates back into tile vectors.</summary>
    public static Vec2i[] UnpackTargetCoords(ushort[] targetCoords, int count)
    {
        var updated = new Vec2i[count];

        for (var i = 0; i < count; i++)
            updated[i] = new(targetCoords[i] & 0xFF, targetCoords[i] >> 8);

        return updated;
    }

    /// <summary>Stamps deterministic crypt creature flats onto valid target tiles for crypt interiors.</summary>
    public static void PopulateCryptCreatures(
        ArenaAreaKind areaKind,
        WorldLocationState location,
        WorldPlaceState place,
        WorldOutdoorReturn outdoor,
        ushort gameFlags,
        InfDescriptor? inf,
        byte[] cryptTable,
        IReadOnlyList<Vec2i> targets,
        ArenaRng rng,
        ushort[] wallPlane)
    {
        if (areaKind != ArenaAreaKind.Interior
            || place.BuildingKind != WorldGeography.BuildingKindCrypt
            || inf == null
            || cryptTable.Length < 2
            || targets.Count == 0)
        {
            return;
        }

        var automapKey = ComputeCryptAutomapKey(areaKind, location, place, outdoor, gameFlags);
        var entryIdx = ArenaRng.FromSeed(automapKey).Range(0, cryptTable.Length / 2);
        var rawCount = cryptTable[entryIdx * 2];
        var kindIdx = (byte)(cryptTable[entryIdx * 2 + 1] - 1);

        if (!inf.ItemFlats.TryGetValue(32 + kindIdx, out var flatId) || !HasValidTarget(targets))
            return;

        var iterations = rawCount == 0 ? 0x10000 : rawCount;
        var mapWord = (ushort)(0x8200 | (flatId & 0xFF));
        StampCryptTargets(targets, rng, wallPlane, iterations, mapWord);
    }

    /// <summary>Promotes flat 0 to flat 1 in palace interiors when the local ruler is female.</summary>
    public static void PromotePalaceQueenFlats(
        ArenaAreaKind areaKind, int buildingKind, uint rulerSeed, ushort[] wallPlane)
    {
        if (areaKind != ArenaAreaKind.Interior
            || buildingKind != WorldGeography.BuildingKindPalace
            || !ArenaSprintfFormatter.IsRulerFemale((byte)(rulerSeed & 0xFFu)))
        {
            return;
        }

        for (var i = 0; i < wallPlane.Length; i++)
        {
            var w = wallPlane[i];

            if ((w >> 12) == 0x8 && (w & 0x00FF) == 0)
                wallPlane[i] = (ushort)((w & 0xFF00) | 1);
        }
    }

    private static uint ComputeCryptAutomapKey(
        ArenaAreaKind areaKind,
        WorldLocationState location,
        WorldPlaceState place,
        WorldOutdoorReturn outdoor,
        ushort gameFlags)
    {
        var wildFineX = outdoor.AreaKind == ArenaAreaKind.Wilderness ? outdoor.Position.X : 0;
        var wildFineY = outdoor.AreaKind == ArenaAreaKind.Wilderness ? outdoor.Position.Y : 0;
        return DosAutomapCodec.ComputeAutomapKey(
            false,
            (int)areaKind,
            false,
            location.LocationKind,
            location.ProvinceIndex,
            location.LocationId,
            place.CurrentFloorLevel,
            (gameFlags & 0x4000) != 0,
            outdoor.WildBlockOrigin.X,
            outdoor.WildBlockOrigin.Y,
            wildFineX,
            wildFineY);
    }

    private static bool HasValidTarget(IReadOnlyList<Vec2i> targets)
    {
        for (var i = 0; i < targets.Count; i++)
        {
            if (targets[i].X != 0xFF || targets[i].Y != 0xFF)
                return true;
        }

        return false;
    }

    private static void StampCryptTargets(
        IReadOnlyList<Vec2i> targets, ArenaRng rng, ushort[] wallPlane, int iterations, ushort mapWord)
    {
        for (var step = 0; step < iterations; step++)
        {
            var cycle = new LootRngCycleDetector(rng);

            while (true)
            {
                var pt = targets[rng.Range(0, targets.Count)];

                if (pt.X != 0xFF || pt.Y != 0xFF)
                {
                    if ((uint)pt.X < LevelVoxelGrid.GridDim && (uint)pt.Y < LevelVoxelGrid.GridDim)
                        wallPlane[(pt.Y << 7) | pt.X] = mapWord;

                    break;
                }

                if (cycle.CheckCycled(rng))
                    return;
            }
        }
    }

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
