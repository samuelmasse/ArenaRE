namespace ArenaRE;

/// <summary>Pure wilderness 64x64 grid seeding, block picking, RLE export/compression, gate nudging, and search rules.</summary>
public static class WildernessBlockRules
{
    /// <summary>Wilderness 64x64 block grid dimension.</summary>
    public const int WildGridDim = 64;
    /// <summary>Total cells in the deterministic 64x64 wilderness block map (4,096).</summary>
    public const int WildGridCells = WildGridDim * WildGridDim;
    /// <summary>World-unit shift per 64-tile wilderness quadrant (0x2000).</summary>
    public const int WildBlockStepUnits = 0x2000;
    /// <summary>Initial previous-word register value used when exporting city gates into WILD001..004.</summary>
    public const ushort WildCompressedDestOffset = 0x6000;

    private const int WorldMaxUnits = LevelVoxelGrid.GridDim * LevelVoxelGrid.TileUnits;
    private const int WildGateNudgeStep = 0x012C;
    private const ushort OutOfBoundsCeilingMargin = 0xE000;

    private static readonly Vec2i[] QuadrantOrigins = [new(0, 0), new(64, 0), new(0, 64), new(64, 64)];

    /// <summary>Quadrant top-left origins inside the 128x128 voxel grid for WILD001..WILD004 export.</summary>
    public static ReadOnlySpan<Vec2i> WildQuadrantOrigins => QuadrantOrigins;

    /// <summary>Computes the 32-bit wilderness seed from the first 4 ASCII bytes of the settlement name.</summary>
    public static uint ComputeWildSeed(string cityName)
    {
        uint seed = 0;
        var len = Math.Min(4, cityName.Length);

        for (var i = 0; i < len; i++)
            seed |= (uint)(byte)cityName[i] << (i * 8);

        return seed == 0 ? 1u : seed;
    }

    /// <summary>Clamps a 2x2 sliding window origin within the 64x64 wilderness grid.</summary>
    public static Vec2i ClampWildOrigin(Vec2i origin) =>
        new(Math.Clamp(origin.X, 0, WildGridDim - 2), Math.Clamp(origin.Y, 0, WildGridDim - 2));

    /// <summary>Rolls a single weighted WILD###.RMD block ID from the catalog block lists.</summary>
    public static byte PickWildernessBlock(ReadOnlySpan<WildWeightedBlockList> lists, ArenaRng rng)
    {
        var roll = rng.Next();
        var chosen = lists[^1];

        for (var i = 0; i < lists.Length; i++)
        {
            var weight = lists[i].Weight;

            if (roll < weight)
            {
                chosen = lists[i];
                break;
            }

            roll = (ushort)(roll - weight);
        }

        var pickByte = (byte)(rng.Next() & 0xFF);
        return chosen.Blocks.Length > 0 ? chosen.Blocks[pickByte % chosen.Blocks.Length] : (byte)5;
    }

    /// <summary>Extracts one 64x64 quadrant from the 128x128 city grid planes into 12,288 wilderness export words.</summary>
    public static void ExtractCityQuadrant(
        ushort[] floorPlane,
        ushort[] wallPlane,
        ushort[] ceilPlane,
        Vec2i origin,
        Vec2i mapSize,
        Span<ushort> blockWords)
    {
        for (var row = 0; row < RmdChunk.ChunkDim; row++)
        {
            for (var col = 0; col < RmdChunk.ChunkDim; col++)
            {
                var srcWordIdx = ((origin.Y + row) << 7) | (origin.X + col);
                var dstIdx = (row << 6) | col;
                TransformExportWallCell(
                    wallPlane[srcWordIdx], ceilPlane, srcWordIdx, mapSize, out var outWall, out var outCeil);

                blockWords[dstIdx] = (ushort)(floorPlane[srcWordIdx] & 0x0FFF);
                blockWords[RmdChunk.PlaneWords + dstIdx] = outWall;
                blockWords[RmdChunk.PlaneWords * 2 + dstIdx] = outCeil;
            }
        }
    }

    /// <summary>Compresses a 16-bit word buffer using Arena's word-RLE format with zero initial previous word.</summary>
    public static byte[] CompressWildernessBlock(ReadOnlySpan<ushort> words) => CompressWildernessBlock(words, 0);

    /// <summary>Compresses a 16-bit word buffer using Arena's word-RLE format.</summary>
    public static byte[] CompressWildernessBlock(ReadOnlySpan<ushort> words, ushort initialPrev)
    {
        var output = new List<ushort>(words.Length / 2 + 16);
        var headerCount = (ushort)words.Length;
        output.Add(headerCount);

        if (words.IsEmpty)
            return WriteWordsLittleEndian(output);

        var srcIdx = 0;
        var runMode = 0;
        var litStart = 0;
        var prevWord = initialPrev;
        ushort runCount = 1;

        while (srcIdx < words.Length)
        {
            runCount = 1;
            var curWord = words[srcIdx++];
            var lookahead = srcIdx < words.Length ? words[srcIdx] : headerCount;

            if (lookahead != curWord)
            {
                litStart = srcIdx - 1;
                runMode = 1;
            }
            else
            {
                runMode = 2;
            }

            if (ScanCompressionRun(words, ref srcIdx, runMode, litStart, ref prevWord, ref curWord, ref runCount, output))
                break;
        }

        EmitCompressionRun(words, runMode, litStart, prevWord, runCount, output);
        return WriteWordsLittleEndian(output);
    }

    /// <summary>Applies 16-bit wrapping gate-exit spawn nudge when transitioning from a city gate into wilderness.</summary>
    public static Vec2i NudgeWildernessGateSpawn(Vec2i position, Vec2i rawOutside, Vec2i gateTile)
    {
        var playerSq = (ushort)((((rawOutside.Y >> 7) & 0x7F) << 8) | (((rawOutside.X >> 7) & 0x7F) << 1));
        var gateSq = (ushort)(((gateTile.Y & 0x7F) << 8) | ((gateTile.X & 0x7F) << 1));
        var step = WildGateNudgeStep;
        var diff = (ushort)(playerSq - gateSq);

        if ((short)diff < 0)
        {
            step = -step;
            diff = (ushort)(0u - diff);
        }

        var px = position.X;
        var py = position.Y;

        if (diff > 0x0100) { px = (ushort)(px - step); py = (ushort)(py - step); }
        else if (diff == 0x0100) { py = (ushort)(py - step); }
        else if (diff > 0x0080) { px = (ushort)(px + step); py = (ushort)(py - step); }
        else { px = (ushort)(px - step); }

        return new(px, py);
    }

    /// <summary>Scans the 64x64 wilderness grid for the nearest block matching any ID in <paramref name="targetBlockIds"/>.</summary>
    public static WildernessNearestBlockResult FindNearestWildernessBlock(
        ReadOnlySpan<byte> wildGrid,
        Vec2i playerGlobalBlock,
        ReadOnlySpan<byte> targetBlockIds)
    {
        if (targetBlockIds.IsEmpty || wildGrid.Length < WildGridCells)
            return new(false, default, ushort.MaxValue, 0);

        var bestDist = int.MaxValue;
        var bestCoord = default(Vec2i);
        byte bestBlock = 0;
        var found = false;

        for (var row = 0; row < WildGridDim; row++)
        {
            for (var col = 0; col < WildGridDim; col++)
            {
                var blockByte = wildGrid[(row << 6) | col];

                if (!targetBlockIds.Contains(blockByte))
                    continue;

                var absDx = Math.Abs(playerGlobalBlock.X - col);
                var absDy = Math.Abs(playerGlobalBlock.Y - row);

                if (absDx > absDy)
                    (absDx, absDy) = (absDy, absDx);

                var dist = (absDx >> 2) + absDy;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestCoord = new(col, row);
                    bestBlock = blockByte;
                    found = true;
                }
            }
        }

        return new(found, bestCoord, found ? bestDist : ushort.MaxValue, bestBlock);
    }

    /// <summary>Copies a 64x64 tile quadrant between two 128x128 voxel planes.</summary>
    public static void CopyQuadrantTiles(ushort[] src, ushort[] dst, int srcOx, int srcOy, int dstOx, int dstOy)
    {
        for (var y = 0; y < RmdChunk.ChunkDim; y++)
        {
            var srcOff = ((srcOy + y) << 7) | srcOx;
            var dstOff = ((dstOy + y) << 7) | dstOx;
            src.AsSpan(srcOff, RmdChunk.ChunkDim).CopyTo(dst.AsSpan(dstOff, RmdChunk.ChunkDim));
        }
    }

    /// <summary>Builds a reverse lookup map from INF flat index to item ID.</summary>
    public static Dictionary<int, int> BuildFlatToItemMap(InfDescriptor? inf)
    {
        var map = new Dictionary<int, int>();

        if (inf == null)
            return map;

        foreach (var kv in inf.ItemFlats)
            map[kv.Value] = kv.Key;

        return map;
    }

    /// <summary>Clamps a wilderness world coordinate inside the active 128x128 world margin.</summary>
    public static Vec3i ClampWildSpawnPosition(int px, int py, int z) =>
        new(Math.Clamp(px, 64, WorldMaxUnits - 64), Math.Clamp(py, 64, WorldMaxUnits - 64), z);

    private static void TransformExportWallCell(
        ushort wallWord,
        ushort[] ceilPlane,
        int srcWordIdx,
        Vec2i mapSize,
        out ushort outWall,
        out ushort outCeil)
    {
        outWall = 0;
        outCeil = 0;

        var lo = (byte)(wallWord & 0xFF);
        var hi = (byte)(wallWord >> 8);

        if (lo != hi || wallWord == 0)
            return;

        if ((wallWord & 0x8000) != 0)
        {
            if ((wallWord >> 12) == 0x0A && (lo & 0x3F) is >= 0x33 and <= 0x35)
            {
                outWall = 0x3030;
                outCeil = 0xB0B0;
            }

            return;
        }

        switch (lo)
        {
            case 0x2F: outWall = 0x3030; outCeil = 0x3030; break;
            case 0x2D: outWall = 0x2F2F; outCeil = 0x3030; break;
            case 0x2E: outWall = 0x2E2E; outCeil = 0x3030; break;
            default: return;
        }

        var nextCeilWord = ReadNextExportCeilingWord(ceilPlane, srcWordIdx, mapSize);
        outCeil = (ushort)(outCeil | (nextCeilWord & 0x8080));
    }

    private static ushort ReadNextExportCeilingWord(ushort[] ceilPlane, int srcWordIdx, Vec2i mapSize)
    {
        var nextWordIdx = srcWordIdx + 1;

        if ((uint)nextWordIdx >= (uint)ceilPlane.Length)
            return 0;

        var nextCol = nextWordIdx & (LevelVoxelGrid.GridDim - 1);
        var nextRow = nextWordIdx >> 7;

        if (nextCol >= mapSize.X || nextRow >= mapSize.Y)
            return OutOfBoundsCeilingMargin;

        return ceilPlane[nextWordIdx];
    }

    private static bool ScanCompressionRun(
        ReadOnlySpan<ushort> words,
        ref int srcIdx,
        int runMode,
        int litStart,
        ref ushort prevWord,
        ref ushort curWord,
        ref ushort runCount,
        List<ushort> output)
    {
        while (true)
        {
            if (srcIdx >= words.Length)
                return true;

            prevWord = curWord;
            curWord = words[srcIdx++];

            if (curWord != prevWord)
            {
                if (runMode == 1)
                {
                    runCount++;
                    continue;
                }

                EmitCompressionRun(words, 2, litStart, prevWord, runCount, output);
            }
            else
            {
                if (runMode == 2)
                {
                    runCount++;
                    continue;
                }

                EmitCompressionRun(words, 1, litStart, prevWord, runCount, output);
            }

            srcIdx--;
            return false;
        }
    }

    private static void EmitCompressionRun(
        ReadOnlySpan<ushort> words,
        int runMode,
        int litStart,
        ushort prevWord,
        ushort runCount,
        List<ushort> output)
    {
        if (runMode == 2)
        {
            output.Add((ushort)(0u - runCount));
            output.Add(prevWord);
            return;
        }

        output.Add(runCount);

        for (var idx = 0; idx < runCount; idx++)
            output.Add(words[litStart + idx]);
    }

    private static byte[] WriteWordsLittleEndian(List<ushort> words)
    {
        var bytes = new byte[words.Count * 2];

        for (var i = 0; i < words.Count; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2, 2), words[i]);

        return bytes;
    }
}
