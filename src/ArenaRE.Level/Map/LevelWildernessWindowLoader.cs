namespace ArenaRE;

/// <summary>Loads 2x2 wilderness .RMD quadrant windows into <see cref="LevelVoxelGrid"/> and spawns newly entered quadrant Ents.</summary>
[Level]
public class LevelWildernessWindowLoader(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    WildernessWindowState window,
    LevelWildernessEntShifter entShifter)
{
    private const ushort GameFlagDayActive = 0b0000_0010_0000_0000;
    private const ushort GameFlagNightActive = 0b0000_0100_0000_0000;

    /// <summary>Populates the 64x64 wilderness grid deterministically from the settlement name or saved wild seed.</summary>
    public void PopulateWildernessGrid(bool returning)
    {
        var wildSeed = returning
            ? session.State.Flags.WildSeed
            : WildernessBlockRules.ComputeWildSeed(session.Geography.Location.LocationName);
        session.State.Flags.WildSeed = wildSeed;

        var wildRng = ArenaRng.FromSeed(wildSeed);
        var lists = content.Catalog.Tables.Domains.LevelSim.WorldGen.WildBlockLists;
        var wildGrid = window.WildGrid;

        for (var i = 0; i < wildGrid.Length; i++)
            wildGrid[i] = WildernessBlockRules.PickWildernessBlock(lists, wildRng);

        wildGrid[(31 << 6) | 31] = 1;
        wildGrid[(31 << 6) | 32] = 2;
        wildGrid[(32 << 6) | 31] = 3;
        wildGrid[(32 << 6) | 32] = 4;
    }

    /// <summary>Loads all four 64x64 quadrants of the active 2x2 wilderness window into <see cref="LevelVoxelGrid"/>.</summary>
    public void LoadFullWildernessWindow()
    {
        for (var qy = 0; qy < 2; qy++)
        {
            for (var qx = 0; qx < 2; qx++)
            {
                var slot = (qy << 1) | qx;
                var blockId = window.WildGrid[((window.Origin.Y + qy) << 6) | (window.Origin.X + qx)];
                window.LoadedWindowBlocks[slot] = blockId;
                StampWildChunkInto(
                    grid.FloorPlane,
                    grid.WallPlane,
                    grid.CeilingPlane,
                    qx * RmdChunk.ChunkDim,
                    qy * RmdChunk.ChunkDim,
                    blockId);
            }
        }
    }

    /// <summary>Shifts Ents, annotations, automap, and quadrant planes after crossing a 64-tile quadrant boundary.</summary>
    public void ApplyWindowShift(Vec2i oldOrigin, Vec2i newOrigin, int shiftX, int shiftY, int tileDx, int tileDy)
    {
        entShifter.ShiftLiveEnts(shiftX, shiftY);
        entShifter.ShiftGridAnnotationsAndAutomap(shiftX, shiftY, tileDx, tileDy);
        UpdateWildernessWindowAfterShift(oldOrigin, newOrigin, tileDx, tileDy);
    }

    /// <summary>Shifts retained quadrant tiles, loads newly entered .RMD quadrants, and spawns Ents only in new quadrants.</summary>
    public void UpdateWildernessWindowAfterShift(Vec2i oldOrigin, Vec2i newOrigin, int tileDx, int tileDy)
    {
        var dqx = tileDx >> 6;
        var dqy = tileDy >> 6;
        Span<byte> oldBlocks =
        [
            window.LoadedWindowBlocks[0],
            window.LoadedWindowBlocks[1],
            window.LoadedWindowBlocks[2],
            window.LoadedWindowBlocks[3],
        ];
        Span<byte> newBlocks =
        [
            window.WildGrid[(newOrigin.Y << 6) | newOrigin.X],
            window.WildGrid[(newOrigin.Y << 6) | (newOrigin.X + 1)],
            window.WildGrid[((newOrigin.Y + 1) << 6) | newOrigin.X],
            window.WildGrid[((newOrigin.Y + 1) << 6) | (newOrigin.X + 1)],
        ];

        var nextFloor = new ushort[LevelVoxelGrid.GridCells];
        var nextWall = new ushort[LevelVoxelGrid.GridCells];
        var nextCeil = new ushort[LevelVoxelGrid.GridCells];
        Span<bool> isNewQuadrant = [false, false, false, false];

        RebuildShiftedPlanes(oldOrigin, newOrigin, dqx, dqy, oldBlocks, newBlocks, nextFloor, nextWall, nextCeil, isNewQuadrant);

        nextFloor.AsSpan().CopyTo(grid.FloorPlane);
        nextWall.AsSpan().CopyTo(grid.WallPlane);
        nextCeil.AsSpan().CopyTo(grid.CeilingPlane);
        newBlocks.CopyTo(window.LoadedWindowBlocks);
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~(GameFlagDayActive | GameFlagNightActive));

        SpawnNewQuadrantEnts(isNewQuadrant);
    }

    private void RebuildShiftedPlanes(
        Vec2i oldOrigin,
        Vec2i newOrigin,
        int dqx,
        int dqy,
        ReadOnlySpan<byte> oldBlocks,
        ReadOnlySpan<byte> newBlocks,
        ushort[] nextFloor,
        ushort[] nextWall,
        ushort[] nextCeil,
        Span<bool> isNewQuadrant)
    {
        for (var qy = 0; qy < 2; qy++)
        {
            for (var qx = 0; qx < 2; qx++)
            {
                var newSlot = (qy << 1) | qx;
                var srcQx = qx - dqx;
                var srcQy = qy - dqy;
                var dstOx = qx * RmdChunk.ChunkDim;
                var dstOy = qy * RmdChunk.ChunkDim;

                if ((uint)srcQx < 2u
                    && (uint)srcQy < 2u
                    && oldOrigin.X + srcQx == newOrigin.X + qx
                    && oldOrigin.Y + srcQy == newOrigin.Y + qy
                    && oldBlocks[(srcQy << 1) | srcQx] == newBlocks[newSlot])
                {
                    var srcOx = srcQx * RmdChunk.ChunkDim;
                    var srcOy = srcQy * RmdChunk.ChunkDim;
                    WildernessBlockRules.CopyQuadrantTiles(grid.FloorPlane, nextFloor, srcOx, srcOy, dstOx, dstOy);
                    WildernessBlockRules.CopyQuadrantTiles(grid.WallPlane, nextWall, srcOx, srcOy, dstOx, dstOy);
                    WildernessBlockRules.CopyQuadrantTiles(grid.CeilingPlane, nextCeil, srcOx, srcOy, dstOx, dstOy);
                }
                else
                {
                    isNewQuadrant[newSlot] = true;
                    StampWildChunkInto(nextFloor, nextWall, nextCeil, dstOx, dstOy, newBlocks[newSlot]);
                }
            }
        }
    }

    private void SpawnNewQuadrantEnts(ReadOnlySpan<bool> isNewQuadrant)
    {
        var inf = grid.Meta.Inf;
        var flatToItem = WildernessBlockRules.BuildFlatToItemMap(inf);

        for (var qy = 0; qy < 2; qy++)
        {
            for (var qx = 0; qx < 2; qx++)
            {
                if (!isNewQuadrant[(qy << 1) | qx])
                    continue;

                entShifter.SpawnQuadrantEnts(
                    qx * RmdChunk.ChunkDim,
                    qy * RmdChunk.ChunkDim,
                    RmdChunk.ChunkDim,
                    RmdChunk.ChunkDim,
                    inf,
                    flatToItem);
            }
        }
    }

    private void StampWildChunkInto(ushort[] floorDst, ushort[] wallDst, ushort[] ceilDst, int ox, int oy, int blockId)
    {
        if (!TryReadWildernessBlockBytes(blockId, out var bytes) || bytes.Length < 2)
            return;

        var chunk = RmdChunk.Parse(bytes);

        for (var y = 0; y < RmdChunk.ChunkDim; y++)
        {
            var srcOff = y * RmdChunk.ChunkDim;
            var dstOff = ((oy + y) << 7) | ox;
            chunk.Floor.AsSpan(srcOff, RmdChunk.ChunkDim).CopyTo(floorDst.AsSpan(dstOff, RmdChunk.ChunkDim));
            chunk.Walls.AsSpan(srcOff, RmdChunk.ChunkDim).CopyTo(wallDst.AsSpan(dstOff, RmdChunk.ChunkDim));
            chunk.Ceiling.AsSpan(srcOff, RmdChunk.ChunkDim).CopyTo(ceilDst.AsSpan(dstOff, RmdChunk.ChunkDim));
        }
    }

    private bool TryReadWildernessBlockBytes(int blockId, out byte[] bytes)
    {
        var stem = $"WILD{blockId:D3}";
        var fileName = $"{stem}.RMD";

        if (blockId is >= 0 and <= 4)
        {
            if (session.State.Archive.WorkingFiles.TryGetValue(stem, out var exported) && exported.Length >= 2)
            {
                bytes = exported;
                return true;
            }

            if (session.State.Archive.WorkingFiles.TryGetValue(fileName, out exported) && exported.Length >= 2)
            {
                bytes = exported;
                return true;
            }
        }

        return content.Archive.TryReadAllBytes(fileName, out bytes);
    }
}
