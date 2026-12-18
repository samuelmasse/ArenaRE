namespace ArenaRE;

/// <summary>Parsed 64x64 three-plane wilderness terrain chunk from an Arena .RMD file (WILD###.RMD).</summary>
public readonly record struct RmdChunk(ushort[] Floor, ushort[] Walls, ushort[] Ceiling)
{
    public const int ChunkDim = 64;
    public const int PlaneWords = ChunkDim * ChunkDim;
    public const int TotalWords = PlaneWords * 3;
    public const int TotalBytes = TotalWords * 2;

    /// <summary>Parses raw or word-RLE compressed .RMD bytes into Floor, Walls, and Ceiling 64x64 planes.</summary>
    public static RmdChunk Parse(ReadOnlySpan<byte> raw)
    {
        if (raw.Length < 2)
            throw new InvalidDataException("RMD file too small.");

        var uncompWords = BinaryPrimitives.ReadUInt16LittleEndian(raw[..2]);
        var allWords = new ushort[TotalWords];

        if (uncompWords == 0)
        {
            if (raw.Length < TotalBytes)
                throw new InvalidDataException($"Uncompressed RMD too small ({raw.Length} B, expected {TotalBytes} B).");

            for (var i = 0; i < TotalWords; i++)
                allWords[i] = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(i * 2, 2));
        }
        else
        {
            var targetWords = Math.Min((int)uncompWords, TotalWords);
            RleCodec.DecompressRleWords(raw[2..], allWords.AsSpan(0, targetWords));
        }

        var floor = allWords.AsSpan(0, PlaneWords).ToArray();
        var walls = allWords.AsSpan(PlaneWords, PlaneWords).ToArray();
        var ceiling = allWords.AsSpan(PlaneWords * 2, PlaneWords).ToArray();
        return new(floor, walls, ceiling);
    }
}
