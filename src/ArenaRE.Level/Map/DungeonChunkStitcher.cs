namespace ArenaRE;

/// <summary>Pure procedural dungeon chunk stitching, border walls, stair placement, and flat-light rebuilding.</summary>
public static class DungeonChunkStitcher
{
    /// <summary>Tile dimension of one RANDOM1.MIF dungeon chunk (32).</summary>
    public const int ChunkTileSize = 32;
    /// <summary>Byte step between adjacent chunks in the same row (0x0040).</summary>
    public const ushort ChunkColByteStep = 0x0040;
    /// <summary>Byte step between adjacent chunk rows (0x2000).</summary>
    public const ushort ChunkRowByteStep = 0x2000;
    /// <summary>Default solid wall fill written across the 128x128 wall plane before chunk assembly.</summary>
    public const ushort TileWallFill = 0x0101;
    /// <summary>Indestructible perimeter wall word written around procedural dungeon bounds.</summary>
    public const ushort TileBorderWall = 0x7800;
    /// <summary>Wall tile byte for up stairs in RD1.INF (0x1D).</summary>
    public const byte TileStairsUp = 0x1D;
    /// <summary>Wall tile byte for down stairs in RD1.INF (0x1C).</summary>
    public const byte TileStairsDown = 0x1C;
    /// <summary>Maximum cumulative TARG target count accepted when stitching chunks (64).</summary>
    public const byte MaxTargetEntries = 0x40;

    private const byte WallFlatMarker = 0x80;

    /// <summary>Computes floor-0 player world coordinates from <paramref name="startCell"/>.</summary>
    public static DungeonStartPosition ComputeDungeonStartPosition(byte startCell, DungeonAssetCatalog dungeonAssets)
    {
        var mapOff = ReadStairMapOffset(startCell, dungeonAssets);
        var col = (ushort)((byte)(mapOff & 0xFFu) >> 1);
        var row = (ushort)(mapOff >> 8);
        return new((ushort)((col << 7) + 0x0040u), (ushort)((row << 7) + 0x00C0u));
    }

    /// <summary>Resolves the 2D voxel tile coordinate of stair cell byte <paramref name="stairCell"/>.</summary>
    public static Vec2i ComputeStairCellTile(byte stairCell, DungeonAssetCatalog dungeonAssets)
    {
        var mapOff = ReadStairMapOffset(stairCell, dungeonAssets);
        return new((byte)(mapOff & 0xFFu) >> 1, mapOff >> 8);
    }

    /// <summary>Writes perimeter border walls along the first and last rows and columns of <paramref name="wallPlane"/>.</summary>
    public static void DrawDungeonBorder(ushort[] wallPlane, int mapWidth, int mapHeight)
    {
        var width = Math.Clamp(mapWidth, 0, LevelVoxelGrid.GridDim);
        var height = Math.Clamp(mapHeight, 0, LevelVoxelGrid.GridDim);

        if (width == 0 || height == 0)
            return;

        var bottomRowBase = (height - 1) << 7;

        for (var col = 0; col < width; col++)
        {
            wallPlane[col] = TileBorderWall;
            wallPlane[bottomRowBase + col] = TileBorderWall;
        }

        var rightCol = width - 1;

        for (var row = 0; row < height; row++)
        {
            var rowBase = row << 7;
            wallPlane[rowBase] = TileBorderWall;
            wallPlane[rowBase + rightCol] = TileBorderWall;
        }
    }

    /// <summary>Stitches one 32x32 RANDOM1.MIF chunk at <paramref name="chunkOffset"/> into planes and annotations.</summary>
    public static bool LoadDungeonChunk(
        MifLevel chunkLevel,
        ushort chunkOffset,
        DungeonFloorPlanes planes,
        DungeonFloorAnnotations annotations)
    {
        annotations.Lights.Clear();

        if (chunkLevel.Locks.Count > 0xFF)
            return false;

        if (chunkLevel.Locks.Count > 0)
            annotations.Locks.AddRange(chunkLevel.Locks);

        AppendRelocatedTargets(chunkLevel.Targets, chunkOffset, annotations.Targets);

        if (chunkLevel.Triggers.Count > 0)
            annotations.Triggers.AddRange(chunkLevel.Triggers);

        if (chunkLevel.Lights.Count > 0)
            annotations.Lights.AddRange(chunkLevel.Lights);

        CopyChunkPlane(chunkLevel.Floor, planes.FloorPlane, chunkOffset);
        CopyChunkPlane(chunkLevel.Walls, planes.WallPlane, chunkOffset);
        return true;
    }

    /// <summary>Assembles all 32x32 chunks for <paramref name="level"/>, marks paired stairs, and draws the perimeter border.</summary>
    public static bool TryBuildDungeonLevel(
        DungeonLayoutPlan layout,
        byte level,
        MifMap? randomMif,
        DungeonAssetCatalog dungeonAssets,
        DungeonFloorPlanes planes,
        DungeonFloorAnnotations annotations,
        out ushort chunkGroup,
        out List<DungeonChunkPlacement> chunks)
    {
        chunkGroup = 0;
        chunks = [];
        planes.WallPlane.AsSpan(0, Math.Min(planes.WallPlane.Length, LevelVoxelGrid.GridCells)).Fill(TileWallFill);

        var rows = layout.MapHeight >> 5;
        var cols = layout.MapWidth >> 5;

        if (rows == 0 || cols == 0)
            return false;

        var levelRng = ArenaRng.FromSeed(layout.DungeonSeed + level);
        chunkGroup = (ushort)((levelRng.Next() & 3u) << 3);

        if (!StitchAllChunks(rows, cols, chunkGroup, levelRng, randomMif, planes, annotations, chunks))
            return false;

        MarkFloorStairs(layout, level, planes.WallPlane, dungeonAssets);
        DrawDungeonBorder(planes.WallPlane, layout.MapWidth, layout.MapHeight);
        return true;
    }

    /// <summary>Scans floor and wall flats across active bounds and rebuilds static point lights.</summary>
    public static void RebuildFlatLights(
        ushort[] floorPlane,
        ushort[] wallPlane,
        int mapWidth,
        int mapHeight,
        InfDescriptor? inf,
        List<MifLight> lights)
    {
        lights.Clear();

        if (inf == null)
            return;

        var clampedW = Math.Clamp(mapWidth, 0, LevelVoxelGrid.GridDim);
        var clampedH = Math.Clamp(mapHeight, 0, LevelVoxelGrid.GridDim);
        var flats = inf.Flats;

        for (var row = 0; row < clampedH; row++)
        {
            var worldY = (row << 7) + LevelVoxelGrid.TileHalfUnits;
            var rowBase = row << 7;

            for (var col = 0; col < clampedW; col++)
            {
                var idx = rowBase + col;
                var floorFlat = floorPlane[idx] & 0xFF;
                int flatIndex;

                if (floorFlat != 0)
                    flatIndex = floorFlat - 1;
                else if ((wallPlane[idx] >> 8) == WallFlatMarker)
                    flatIndex = wallPlane[idx] & 0xFF;
                else
                    continue;

                if ((uint)flatIndex >= (uint)flats.Count)
                    continue;

                var lightByte = flats[flatIndex].LightRadius;

                if (lightByte != 0)
                    lights.Add(new((col << 7) + LevelVoxelGrid.TileHalfUnits, worldY, lightByte << 8));
            }
        }
    }

    /// <summary>Initializes planes from optional blank template, builds chunks, fills margins, and rebuilds flat lights.</summary>
    public static bool TryRunDungeonLevelHook(
        DungeonLayoutPlan layout,
        byte level,
        MifMap? randomMif,
        MifMap? blankMif,
        InfDescriptor? inf,
        DungeonAssetCatalog dungeonAssets,
        out DungeonFloorResult result)
    {
        result = default;
        var planes = new DungeonFloorPlanes(
            new ushort[LevelVoxelGrid.GridCells],
            new ushort[LevelVoxelGrid.GridCells],
            new ushort[LevelVoxelGrid.GridCells]);

        if (blankMif != null && blankMif.Levels.Count > 0)
            CityPlanRules.CopyBasePlane(blankMif.Levels[0].Floor, planes.FloorPlane, blankMif.GridSize);

        var annotations = new DungeonFloorAnnotations([], [], [], []);

        if (!TryBuildDungeonLevel(layout, level, randomMif, dungeonAssets, planes, annotations, out var chunkGroup, out var chunks))
            return false;

        VoxelCollisionRules.FillPlaneMargins(planes.FloorPlane, layout.MapWidth, layout.MapHeight, 0);
        RebuildFlatLights(planes.FloorPlane, planes.WallPlane, layout.MapWidth, layout.MapHeight, inf, annotations.Lights);

        var startPos = layout.StairCells.Length > 0
            ? ComputeDungeonStartPosition(layout.StairCells[0], dungeonAssets)
            : new DungeonStartPosition(0x0040, 0x00C0);

        var stairEntry = level * 2;
        var upTile = stairEntry < layout.StairCells.Length
            ? ComputeStairCellTile(layout.StairCells[stairEntry], dungeonAssets)
            : new Vec2i(10, 10);
        var lastLevel = (byte)(layout.LevelCount - 1);
        Vec2i? downTile = lastLevel != level && stairEntry + 1 < layout.StairCells.Length
            ? ComputeStairCellTile(layout.StairCells[stairEntry + 1], dungeonAssets)
            : null;

        result = new(
            layout,
            level,
            chunkGroup,
            chunks,
            planes,
            annotations,
            startPos,
            new(upTile, downTile, DungeonLocationRules.GetDungeonInfoFileName(dungeonAssets)));
        return true;
    }

    private static bool StitchAllChunks(
        int rows,
        int cols,
        ushort chunkGroup,
        ArenaRng levelRng,
        MifMap? randomMif,
        DungeonFloorPlanes planes,
        DungeonFloorAnnotations annotations,
        List<DungeonChunkPlacement> chunks)
    {
        ushort rowOffset = 0;

        for (var row = 0; row < rows; row++)
        {
            var chunkOffset = rowOffset;

            for (var col = 0; col < cols; col++)
            {
                var blockIndex = (ushort)((levelRng.Next() & 7u) + chunkGroup);

                if (randomMif != null)
                {
                    if (blockIndex >= randomMif.Levels.Count)
                        return false;

                    if (!LoadDungeonChunk(randomMif.Levels[blockIndex], chunkOffset, planes, annotations))
                        return false;
                }

                chunks.Add(new(chunkOffset, blockIndex, col, row));
                chunkOffset = (ushort)(chunkOffset + ChunkColByteStep);
            }

            rowOffset = (ushort)(rowOffset + ChunkRowByteStep);
        }

        return true;
    }

    private static void MarkFloorStairs(DungeonLayoutPlan layout, byte level, ushort[] wallPlane, DungeonAssetCatalog dungeonAssets)
    {
        var stairEntry = level * 2;

        if (stairEntry < layout.StairCells.Length)
            MarkStairTile(wallPlane, layout.StairCells[stairEntry], TileStairsUp, dungeonAssets);

        if ((byte)(layout.LevelCount - 1) != level && stairEntry + 1 < layout.StairCells.Length)
            MarkStairTile(wallPlane, layout.StairCells[stairEntry + 1], TileStairsDown, dungeonAssets);
    }

    private static void AppendRelocatedTargets(IReadOnlyList<Vec2i> chunkTargets, ushort chunkOffset, List<Vec2i> targets)
    {
        if (chunkTargets.Count == 0)
            return;

        var addCount = (byte)(chunkTargets.Count & 0xFF);
        var oldCount = (byte)(targets.Count & 0xFF);

        if ((byte)(addCount + oldCount) > MaxTargetEntries)
            return;

        var targetDelta = (ushort)((chunkOffset & 0xFF00u) | ((chunkOffset & 0x00FFu) >> 1));

        for (var i = 0; i < chunkTargets.Count; i++)
        {
            var t = chunkTargets[i];
            var packed = (ushort)(((t.Y & 0xFF) << 8) | (t.X & 0xFF));
            var relocated = (ushort)(packed + targetDelta);
            targets.Add(new(relocated & 0xFF, (relocated >> 8) & 0xFF));
        }
    }

    private static ushort ReadStairMapOffset(byte stairCell, DungeonAssetCatalog dungeonAssets)
    {
        var idx = stairCell >> 1;
        return (uint)idx < (uint)dungeonAssets.StairOffsets.Length ? dungeonAssets.StairOffsets[idx] : dungeonAssets.StairOffsets[0];
    }

    private static void MarkStairTile(ushort[] wallPlane, byte stairCell, byte tileByte, DungeonAssetCatalog dungeonAssets)
    {
        var mapOff = ReadStairMapOffset(stairCell, dungeonAssets);
        var col = (byte)(mapOff & 0xFFu) >> 1;
        var row = mapOff >> 8;

        if ((uint)col < LevelVoxelGrid.GridDim && (uint)row < LevelVoxelGrid.GridDim)
            wallPlane[(row << 7) | col] = (ushort)((tileByte << 8) | tileByte);
    }

    private static void CopyChunkPlane(ushort[] src, ushort[] dst, ushort chunkOffset)
    {
        if (src.Length == 0)
            return;

        var startCol = (byte)(chunkOffset & 0xFFu) >> 1;
        var startRow = chunkOffset >> 8;

        for (var row = 0; row < ChunkTileSize; row++)
        {
            var dstRow = startRow + row;

            if ((uint)dstRow >= LevelVoxelGrid.GridDim)
                break;

            var srcOff = row * ChunkTileSize;

            if (srcOff + ChunkTileSize > src.Length)
                break;

            var copyCols = Math.Min(ChunkTileSize, LevelVoxelGrid.GridDim - startCol);

            if (copyCols > 0)
                src.AsSpan(srcOff, copyCols).CopyTo(dst.AsSpan((dstRow << 7) + startCol, copyCols));
        }
    }
}
