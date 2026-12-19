namespace ArenaRE;

/// <summary>Structured JSON inspection helpers for individual voxel cells inside .MIF levels.</summary>
internal static class VoxelCellJsonInspector
{
    /// <summary>Dumps a single decoded voxel cell (FLOR, MAP1, MAP2, locks, and triggers) as JSON.</summary>
    public static int DumpVoxelCellJson(
        ArenaArchive archive, string mifName, int floor, int col, int row, JsonSerializerOptions jsonOpts)
    {
        if (!archive.TryReadAllBytes(mifName, out var bytes))
        {
            Console.Error.WriteLine($"MIF '{mifName}' not found.");
            return 1;
        }

        var mif = MifMap.Parse(bytes);

        if ((uint)floor >= (uint)mif.Levels.Count)
        {
            Console.Error.WriteLine($"Floor {floor} out of range (0..{mif.Levels.Count - 1}).");
            return 1;
        }

        if ((uint)col >= (uint)mif.GridSize.X || (uint)row >= (uint)mif.GridSize.Y)
        {
            Console.Error.WriteLine($"Cell ({col},{row}) out of range ({mif.GridSize.X}x{mif.GridSize.Y}).");
            return 1;
        }

        var lv = mif.Levels[floor];
        var inf = MifJsonInspector.TryLoadInf(archive, lv.InfoFileName);
        var idx = row * mif.GridSize.X + col;
        var flor = idx < lv.Floor.Length ? lv.Floor[idx] : (ushort)0;
        var map1 = idx < lv.Walls.Length ? lv.Walls[idx] : (ushort)0;
        var map2 = idx < lv.Ceiling.Length ? lv.Ceiling[idx] : (ushort)0;
        var hasLock = lv.Locks.Any(k => k.X == col && k.Y == row);
        var lockRec = lv.Locks.FirstOrDefault(k => k.X == col && k.Y == row);
        var triggers = lv.Triggers.Where(t => t.X == col && t.Y == row).ToArray();
        var payload = new
        {
            mifName = mifName.ToUpperInvariant(),
            floorIndex = floor,
            infoFileName = lv.InfoFileName,
            col,
            row,
            flor = DecodeWord(flor, inf, false),
            map1 = DecodeWord(map1, inf, true),
            map2 = $"0x{map2:X4}",
            lockLevel = hasLock ? (int?)lockRec.LockLevel : null,
            triggers = triggers.Select(t => new { t.SoundIndex, t.TextIndex }).ToArray(),
        };
        Console.WriteLine(JsonSerializer.Serialize(payload, jsonOpts));
        return 0;
    }

    private static object DecodeWord(ushort word, InfDescriptor? inf, bool isWall)
    {
        var lo = word & 0xFF;
        var hi = word >> 8;
        var hiNib = word >> 12;
        var kind = !isWall
            ? (hi is 0x0D or 0xED ? "water" : hi is 0x0E or 0xEE ? "lava" : hi is 0x0C or 0xEC ? "dry_chasm" : "floor")
            : word == 0 ? "empty"
            : hiNib == 0x8 ? "flat"
            : hiNib == 0x9 ? "diagonal"
            : hiNib == 0xA ? "transparent"
            : hiNib == 0xB ? "door"
            : hiNib == 0xC ? "chasm_wall"
            : hiNib == 0xD ? "special"
            : (word >> 15) == 0 && lo == hi ? "solid_wall"
            : (word >> 15) == 0 ? "raised_block" : "other";
        var flatAsset = isWall && hiNib == 0x8 && inf != null && lo < inf.Flats.Count ? inf.Flats[lo].AssetName : null;
        var texSlot = ResolveSlotName(inf, isWall ? lo : (lo & 0x0F) + 1);
        int? raisedBot = kind == "raised_block" ? ((word >> 8) & 0x07) * 8 : null;
        int? raisedSpan = kind == "raised_block" ? ((word >> 11) & 0x0F) * 8 : null;
        return new { hex = $"0x{word:X4}", lo, hi, kind, texSlot, flatAsset, raisedBot, raisedSpan };
    }

    private static string? ResolveSlotName(InfDescriptor? inf, int slotId)
    {
        if (inf == null || slotId <= 0)
            return null;

        for (var i = 0; i < inf.TextureSlots.Count; i++)
        {
            if (inf.TextureSlots[i].TextureId == slotId)
                return $"{inf.TextureSlots[i].AssetName}#{inf.TextureSlots[i].SetFrameIndex}";
        }

        return null;
    }
}
