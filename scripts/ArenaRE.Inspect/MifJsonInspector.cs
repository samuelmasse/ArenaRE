namespace ArenaRE;

/// <summary>Structured JSON inspection helpers for .MIF levels, .INF descriptors, and individual voxel cells.</summary>
internal static class MifJsonInspector
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Attempts to dispatch structured JSON inspection CLI commands (<c>--mif-json</c>, <c>--inf-json</c>, <c>--voxel-cell</c>).</summary>
    public static bool TryRun(ArenaArchive archive, string[] args, out int exitCode)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--mif-json" && i + 1 < args.Length)
            {
                var floor = ParseOptionalFloor(args);
                exitCode = DumpMifJson(archive, args[i + 1], floor);
                return true;
            }

            if (args[i] == "--inf-json" && i + 1 < args.Length)
            {
                exitCode = DumpInfJson(archive, args[i + 1]);
                return true;
            }

            if (args[i] == "--voxel-cell" && i + 4 < args.Length)
            {
                if (!int.TryParse(args[i + 2], out var floor)
                    || !int.TryParse(args[i + 3], out var col)
                    || !int.TryParse(args[i + 4], out var row))
                {
                    Console.Error.WriteLine("Usage: --voxel-cell <mif> <floor> <col> <row>");
                    exitCode = 2;
                    return true;
                }

                exitCode = VoxelCellJsonInspector.DumpVoxelCellJson(archive, args[i + 1], floor, col, row, JsonOpts);
                return true;
            }
        }

        exitCode = 0;
        return false;
    }

    /// <summary>Returns whether <paramref name="args"/> invokes a quiet JSON inspection command.</summary>
    public static bool IsJsonCommand(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--mif-json" or "--inf-json" or "--voxel-cell")
                return true;
        }

        return false;
    }

    private static int? ParseOptionalFloor(string[] args)
    {
        for (var i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--floor" && int.TryParse(args[i + 1], out var floor))
                return floor;
        }

        return null;
    }

    private static int DumpMifJson(ArenaArchive archive, string mifName, int? floorFilter)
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

    private static int DumpInfJson(ArenaArchive archive, string infName)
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
