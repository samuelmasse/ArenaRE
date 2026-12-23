namespace ArenaRE;

/// <summary>Decoded .MIF voxel level file containing header geometry and one or more floor levels.</summary>
public class MifMap(
    Vec2i gridSize,
    int startingLevelIndex,
    IReadOnlyList<Vec2i> startPoints,
    IReadOnlyList<MifLevel> levels,
    byte[] lastLzhufTreeTail)
{
    /// <summary>Initializes a decoded .MIF map with empty decompression tree tail metadata.</summary>
    public MifMap(
        Vec2i gridSize,
        int startingLevelIndex,
        IReadOnlyList<Vec2i> startPoints,
        IReadOnlyList<MifLevel> levels)
        : this(gridSize, startingLevelIndex, startPoints, levels, [])
    {
    }
    private const uint TagMhdr = 0x5244484D;
    private const uint TagLevl = 0x4C56454C;
    private const uint TagName = 0x454D414E;
    private const uint TagInfo = 0x4F464E49;
    private const uint TagNumf = 0x464D554E;
    private const uint TagFlor = 0x524F4C46;
    private const uint TagMap1 = 0x3150414D;
    private const uint TagMap2 = 0x3250414D;
    private const uint TagLock = 0x4B434F4C;
    private const uint TagTrig = 0x47495254;
    private const uint TagTarg = 0x47524154;
    private const uint TagText = 0x54584554;
    private const uint TagLite = 0x4554494C;

    /// <summary>Gets the map width and depth in tiles.</summary>
    public Vec2i GridSize => gridSize;
    /// <summary>Gets the starting level index from MHDR.</summary>
    public int StartingLevelIndex => startingLevelIndex;
    /// <summary>Gets the up to four start points from MHDR (in 128-sub-unit coordinates).</summary>
    public IReadOnlyList<Vec2i> StartPoints => startPoints;
    /// <summary>Gets all levels parsed from this .MIF file.</summary>
    public IReadOnlyList<MifLevel> Levels => levels;
    /// <summary>Gets the trailing 16-byte LZHUF tree window left by the final decompressed map plane.</summary>
    public ReadOnlySpan<byte> LastLzhufTreeTail => lastLzhufTreeTail;

    /// <summary>Parses a .MIF file from <paramref name="data"/>.</summary>
    public static MifMap Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 6)
            throw new InvalidDataException($"Truncated .MIF file ({data.Length} bytes).");

        var tag = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0, 4));
        var headerLen = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));

        if (tag != TagMhdr || 6 + headerLen > data.Length)
            throw new InvalidDataException($"Invalid .MIF MHDR header (tag=0x{tag:X8}, len={headerLen}).");

        var header = data.Slice(6, headerLen);
        var startLevel = header.Length > 0x12 ? header[0x12] : 0;
        var mapWidth = header.Length >= 0x17 ? BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(0x15, 2)) : 0;
        var mapDepth = header.Length >= 0x19 ? BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(0x17, 2)) : 0;
        var starts = ParseStartPoints(header);
        var treeTail = new byte[16];
        var hasTreeTail = false;
        var levels = ParseLevels(data[(6 + headerLen)..], treeTail, ref hasTreeTail);
        return new(new(mapWidth, mapDepth), startLevel, starts, levels, hasTreeTail ? treeTail : []);
    }

    private static List<Vec2i> ParseStartPoints(ReadOnlySpan<byte> header)
    {
        var points = new List<Vec2i>(4);

        if (header.Length < 18)
            return points;

        for (var i = 0; i < 4; i++)
        {
            var x = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(2 + i * 2, 2));
            var y = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(10 + i * 2, 2));
            points.Add(new(x, y));
        }

        return points;
    }

    private static List<MifLevel> ParseLevels(ReadOnlySpan<byte> body, Span<byte> outTreeTail, ref bool hasTreeTail)
    {
        var levels = new List<MifLevel>();
        var cursor = 0;
        MifLevelBuilder? current = null;

        while (cursor + 6 <= body.Length)
        {
            var tag = BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(cursor, 4));
            var chunkLen = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(cursor + 4, 2));
            cursor += 6;

            if (tag == TagLevl)
            {
                if (current != null)
                    levels.Add(current.Build());

                current = new();
                continue;
            }

            if (cursor + chunkLen > body.Length)
                throw new InvalidDataException($"Truncated .MIF chunk 0x{tag:X8} (len={chunkLen}).");

            var payload = body.Slice(cursor, chunkLen);
            cursor += chunkLen;
            current ??= new();
            ApplyChunk(current, tag, payload, outTreeTail, ref hasTreeTail);
        }

        if (current != null)
            levels.Add(current.Build());

        return levels;
    }

    private static void ApplyChunk(
        MifLevelBuilder level, uint tag, ReadOnlySpan<byte> payload, Span<byte> outTreeTail, ref bool hasTreeTail)
    {
        switch (tag)
        {
            case TagName:
                level.Name = ReadNullTerminatedAscii(payload);
                break;

            case TagInfo:
                level.InfoFileName = ReadNullTerminatedAscii(payload);
                break;

            case TagNumf:
                level.NumFloors = payload.Length > 0 ? payload[0] : 0;
                break;

            case TagFlor:
                level.Floor = DecompressLevelPlane(level, payload, outTreeTail, ref hasTreeTail);
                break;

            case TagMap1:
                level.Walls = DecompressLevelPlane(level, payload, outTreeTail, ref hasTreeTail);
                break;

            case TagMap2:
                level.Ceiling = DecompressLevelPlane(level, payload, outTreeTail, ref hasTreeTail);
                break;

            case TagLock:
                level.Locks = ParseLocks(payload);
                break;

            case TagTrig:
                level.Triggers = ParseTriggers(payload);
                break;

            case TagTarg:
                level.Targets = ParseTargets(payload);
                break;

            case TagLite:
                level.Lights = ParseLights(payload);
                break;

            case TagText:
                level.TextPayload = payload.ToArray();
                break;
        }
    }

    private static MifLock[] ParseLocks(ReadOnlySpan<byte> payload)
    {
        var count = payload.Length / 3;
        var arr = new MifLock[count];

        for (var i = 0; i < count; i++)
            arr[i] = new(payload[i * 3], payload[i * 3 + 1], payload[i * 3 + 2]);

        return arr;
    }

    private static MifTrigger[] ParseTriggers(ReadOnlySpan<byte> payload)
    {
        var count = payload.Length / 4;
        var arr = new MifTrigger[count];

        for (var i = 0; i < count; i++)
            arr[i] = new(payload[i * 4], payload[i * 4 + 1], (sbyte)payload[i * 4 + 2], (sbyte)payload[i * 4 + 3]);

        return arr;
    }

    private static Vec2i[] ParseTargets(ReadOnlySpan<byte> payload)
    {
        var count = payload.Length / 2;
        var arr = new Vec2i[count];

        for (var i = 0; i < count; i++)
            arr[i] = new(payload[i * 2], payload[i * 2 + 1]);

        return arr;
    }

    private static MifLight[] ParseLights(ReadOnlySpan<byte> payload)
    {
        var count = payload.Length / 6;
        var arr = new MifLight[count];

        for (var i = 0; i < count; i++)
        {
            var x = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(i * 6, 2));
            var y = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(i * 6 + 2, 2));
            var r = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(i * 6 + 4, 2));
            arr[i] = new(x, y, r);
        }

        return arr;
    }

    private static ushort[] DecompressLevelPlane(
        MifLevelBuilder level, ReadOnlySpan<byte> payload, Span<byte> outTreeTail, ref bool hasTreeTail)
    {
        var raw = LzhufCodec.Decompress(payload, level.TreeTail);

        if (raw.Length > 0)
        {
            level.HasTreeTail = true;
            level.TreeTail.CopyTo(outTreeTail);
            hasTreeTail = true;
        }

        var count = raw.Length / 2;
        var tiles = new ushort[count];

        for (var i = 0; i < count; i++)
            tiles[i] = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(i * 2, 2));

        return tiles;
    }

    private static string ReadNullTerminatedAscii(ReadOnlySpan<byte> payload)
    {
        var len = payload.IndexOf((byte)0);
        var slice = len >= 0 ? payload[..len] : payload;
        return Encoding.ASCII.GetString(slice);
    }

    private class MifLevelBuilder
    {
        public string Name = string.Empty;
        public string InfoFileName = string.Empty;
        public ushort[] Floor = [];
        public ushort[] Walls = [];
        public ushort[] Ceiling = [];
        public MifLock[] Locks = [];
        public MifTrigger[] Triggers = [];
        public Vec2i[] Targets = [];
        public MifLight[] Lights = [];
        public byte[] TextPayload = [];
        public int NumFloors;
        public byte[] TreeTail = new byte[16];
        public bool HasTreeTail;

        public MifLevel Build() =>
            new(
                Name,
                InfoFileName,
                Floor,
                Walls,
                Ceiling,
                Locks,
                Triggers,
                Targets,
                Lights,
                TextPayload,
                NumFloors,
                HasTreeTail ? [.. TreeTail] : []);
    }
}
