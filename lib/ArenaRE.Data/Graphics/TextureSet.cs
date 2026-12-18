namespace ArenaRE;

/// <summary>Wall and floor 64x64 indexed texture array (.SET).</summary>
public class TextureSet(int textureCount, byte[] pixels)
{
    public const int TileSize = 64;
    public const int TileBytes = TileSize * TileSize;

    /// <summary>Gets the number of 64x64 textures stored in this set.</summary>
    public int TextureCount => textureCount;

    /// <summary>Parses a .SET texture array (zero-padding the shipping 1-byte truncation in TBS2.SET).</summary>
    public static TextureSet Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0)
            throw new InvalidDataException("Empty .SET texture array.");

        if (data.Length == TileBytes * 4 - 1)
        {
            var padded = new byte[TileBytes * 4];
            data.CopyTo(padded);
            // Classic Arena reads each 4096-byte tile into the same staging buffer without clearing it,
            // so the missing final byte of tile 3 in TBS2.SET retains tile 2's last byte.
            padded[TileBytes * 4 - 1] = data[TileBytes * 3 - 1];
            return new(4, padded);
        }

        if (data.Length % TileBytes != 0)
            throw new InvalidDataException($"Invalid .SET size {data.Length} (expected multiple of {TileBytes}).");

        return new(data.Length / TileBytes, data.ToArray());
    }

    /// <summary>Returns the 4096-byte indexed pixel data for texture <paramref name="index"/>.</summary>
    public ReadOnlySpan<byte> GetTilePixels(int index) => pixels.AsSpan(index * TileBytes, TileBytes);
}
