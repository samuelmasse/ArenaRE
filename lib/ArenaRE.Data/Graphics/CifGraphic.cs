namespace ArenaRE;

/// <summary>Multi-frame .CIF image archive consisting of concatenated .IMG frames or raw fixed frames.</summary>
public class CifGraphic(IReadOnlyList<ImgGraphic> frames)
{
    /// <summary>Gets the decoded frames in this .CIF container.</summary>
    public IReadOnlyList<ImgGraphic> Frames => frames;

    /// <summary>Parses all frames from a .CIF byte stream.</summary>
    public static CifGraphic Parse(ReadOnlySpan<byte> data)
    {
        var frames = new List<ImgGraphic>();
        var cursor = 0;

        while (cursor < data.Length)
        {
            if (!ImgGraphic.TryParseHeadered(data[cursor..], out var frame, out var consumed) || consumed <= 0)
                break;

            frames.Add(frame);
            cursor += consumed;
        }

        if (frames.Count > 0 && cursor == data.Length)
            return new(frames);

        if (data.Length > 0 && data.Length % 4096 == 0)
            return ParseRawTileFrames(data, new(64, 64));

        var rawNineTile = InferRawNineTileSize(data.Length);

        if (rawNineTile.X > 0)
            return ParseRawTileFrames(data, rawNineTile);

        if (frames.Count > 0)
            return new(frames);

        throw new InvalidDataException($"Could not parse .CIF container ({data.Length} bytes, stopped at {cursor}).");
    }

    private static Vec2i InferRawNineTileSize(int length) => length switch
    {
        9 * 20 * 20 => new(20, 20),
        9 * 8 * 8 => new(8, 8),
        9 * 3 * 3 => new(3, 3),
        _ => Vec2i.Zero,
    };

    private static CifGraphic ParseRawTileFrames(ReadOnlySpan<byte> data, Vec2i size)
    {
        var frameBytes = size.X * size.Y;
        var count = data.Length / frameBytes;
        var frames = new List<ImgGraphic>(count);

        for (var i = 0; i < count; i++)
        {
            var pixels = data.Slice(i * frameBytes, frameBytes).ToArray();
            frames.Add(new(Vec2i.Zero, size, 0, pixels, null));
        }

        return new(frames);
    }
}
