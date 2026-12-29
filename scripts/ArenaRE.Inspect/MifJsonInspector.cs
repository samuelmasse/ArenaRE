namespace ArenaRE;

/// <summary>Structured JSON inspection helpers for .MIF levels, .INF descriptors, and individual voxel cells.</summary>
internal static class MifJsonInspector
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Dumps a single decoded voxel cell (FLOR, MAP1, MAP2, locks, and triggers) as JSON.</summary>
    public static int DumpVoxelCellJson(ArenaArchive archive, string mifName, int floor, int col, int row) =>
        VoxelCellJsonInspector.DumpVoxelCellJson(archive, mifName, floor, col, row, JsonOpts);

    /// <summary>Dumps a <c>.MIF</c> level summary and metadata payload as JSON.</summary>
    public static int DumpMifJson(ArenaArchive archive, string mifName, int? floorFilter)
    {
        if (!archive.TryReadAllBytes(mifName, out var bytes))
        {
            Console.Error.WriteLine($"MIF '{mifName}' not found.");
            return 1;
        }

        var mif = MifMap.Parse(bytes);
        var levels = new List<object>();

        for (var idx = 0; idx < mif.Levels.Count; idx++)
        {
            if (floorFilter.HasValue && floorFilter.Value != idx)
                continue;

            levels.Add(BuildLevelSummary(archive, mif, idx));
        }

        var payload = new
        {
            mifName = mifName.ToUpperInvariant(),
            width = mif.GridSize.X,
            depth = mif.GridSize.Y,
            startingLevelIndex = mif.StartingLevelIndex,
            levelCount = mif.Levels.Count,
            startPoints = mif.StartPoints.Select(p => new { x = p.X, y = p.Y }).ToArray(),
            levels,
        };
        Console.WriteLine(JsonSerializer.Serialize(payload, JsonOpts));
        return 0;
    }

    private static object BuildLevelSummary(ArenaArchive archive, MifMap mif, int idx)
    {
        var lv = mif.Levels[idx];
        var inf = TryLoadInf(archive, lv.InfoFileName);
        int mw = mif.GridSize.X, mh = mif.GridSize.Y;
        var water = 0;
        var lava = 0;
        var dryChasm = 0;
        var doors = 0;
        var raised = 0;
        var flats = 0;
        var map2NonZero = 0;

        for (var i = 0; i < lv.Walls.Length && i < mw * mh; i++)
        {
            var fhi = i < lv.Floor.Length ? lv.Floor[i] >> 8 : 0;

            if (fhi is 0x0D or 0xED) water++;
            else if (fhi is 0x0E or 0xEE) lava++;
            else if (fhi is 0x0C or 0xEC) dryChasm++;

            var w = lv.Walls[i];

            if ((w >> 12) == 0xB) doors++;
            else if ((w >> 12) == 0x8) flats++;
            else if (w != 0 && (w >> 15) == 0 && (w & 0xFF) != (w >> 8)) raised++;

            if (i < lv.Ceiling.Length && lv.Ceiling[i] != 0)
                map2NonZero++;
        }

        return new
        {
            floorIndex = idx,
            name = lv.Name,
            infoFileName = lv.InfoFileName,
            numFloors = lv.NumFloors,
            ceilingHeight = inf?.Metadata.CeilingHeight,
            hasFog = inf?.Metadata.HasFog ?? false,
            lockCount = lv.Locks.Count,
            triggerCount = lv.Triggers.Count,
            lightCount = lv.Lights.Count,
            waterCount = water,
            lavaCount = lava,
            dryChasmCount = dryChasm,
            doorCount = doors,
            raisedCount = raised,
            flatCount = flats,
            map2NonZeroCount = map2NonZero,
            locks = lv.Locks.Select(k => new { x = k.X, y = k.Y, lockLevel = k.LockLevel }).ToArray(),
            triggers = lv.Triggers.Select(t => new { x = t.X, y = t.Y, soundIndex = t.SoundIndex, textIndex = t.TextIndex }).ToArray(),
            lights = lv.Lights.Select(l => new { x = l.X, y = l.Y, radius = l.Radius }).ToArray(),
        };
    }

    /// <summary>Dumps a decoded <c>.INF</c> descriptor payload as JSON.</summary>
    public static int DumpInfJson(ArenaArchive archive, string infName)
    {
        var inf = TryLoadInf(archive, infName);

        if (inf == null)
        {
            Console.Error.WriteLine($"INF '{infName}' not found.");
            return 1;
        }

        var payload = new
        {
            infName = infName.ToUpperInvariant(),
            metadata = inf.Metadata,
            floorTextures = inf.FloorTextures,
            wallTextures = inf.WallTextures,
            textureSlots = inf.TextureSlots.Select(s => new
            {
                id = s.TextureId,
                asset = s.AssetName,
                frame = s.SetFrameIndex,
                isFloor = s.IsFloorSection,
            }).ToArray(),
            flats = inf.Flats.Select(f => new
            {
                index = f.Index,
                asset = f.AssetName,
                yOffset = f.YOffset,
                heightScale = f.HeightScale,
                flags = $"0x{f.Flags:X2}",
                solid = f.IsSolid,
                fullbright = f.IsFullbright,
                translucent = f.IsTranslucent,
                hanging = f.IsHanging,
                doubleScale = f.IsDoubleScale,
                lightRadius = f.LightRadius,
            }).ToArray(),
            itemFlats = inf.ItemFlats.OrderBy(kv => kv.Key).ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
            sounds = inf.Sounds.Select(s => new { id = s.SoundId, asset = s.AssetName }).ToArray(),
            textCount = inf.TextEntries.Count,
        };
        Console.WriteLine(JsonSerializer.Serialize(payload, JsonOpts));
        return 0;
    }

    internal static InfDescriptor? TryLoadInf(ArenaArchive archive, string infName)
    {
        if (string.IsNullOrWhiteSpace(infName) || !archive.TryReadAllBytes(infName, out var bytes))
            return null;

        return InfDescriptor.Parse(bytes, name => archive.TryReadAllBytes(name, out var b) ? b.Length : -1);
    }
}
