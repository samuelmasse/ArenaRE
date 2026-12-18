namespace ArenaRE;

/// <summary>Okumura 4096-byte ring LZSS decompressor for Arena compressed streams.</summary>
public static class LzssCodec
{
    private const int RingSize = 4096;
    private const int RingMask = RingSize - 1;
    private const int RingInitPos = 0x0FEE;
    private const byte RingFillByte = 0x20;

    /// <summary>Decompresses a raw LZSS payload of <paramref name="compressed"/> bytes into <paramref name="destination"/>.</summary>
    public static int Decompress(ReadOnlySpan<byte> compressed, Span<byte> destination)
    {
        Span<byte> ring = stackalloc byte[RingSize];
        ring[..RingInitPos].Fill(RingFillByte);

        var srcPos = 0;
        var dstPos = 0;
        var ringPos = RingInitPos;
        ushort flagsWord = 0;

        while (true)
        {
            flagsWord >>= 1;

            if ((flagsWord & 0xFF00) == 0)
            {
                if (srcPos >= compressed.Length)
                    break;

                flagsWord = (ushort)(0xFF00 | compressed[srcPos++]);
            }

            if ((flagsWord & 1) != 0)
            {
                if (srcPos >= compressed.Length)
                    break;

                EmitByte(compressed[srcPos++], ring, destination, ref dstPos, ref ringPos);
                continue;
            }

            if (srcPos + 2 > compressed.Length)
                break;

            CopyMatch(compressed[srcPos++], compressed[srcPos++], ring, destination, ref dstPos, ref ringPos);
        }

        return dstPos;
    }

    private static void CopyMatch(
        byte lowByte,
        byte highByte,
        Span<byte> ring,
        Span<byte> destination,
        ref int dstPos,
        ref int ringPos)
    {
        var matchStart = lowByte | ((highByte & 0xF0) << 4);
        var matchCount = (highByte & 0x0F) + 3;

        for (var step = 0; step < matchCount; step++)
            EmitByte(ring[(matchStart + step) & RingMask], ring, destination, ref dstPos, ref ringPos);
    }

    private static void EmitByte(byte value, Span<byte> ring, Span<byte> destination, ref int dstPos, ref int ringPos)
    {
        if (dstPos < destination.Length)
            destination[dstPos++] = value;

        ring[ringPos] = value;
        ringPos = (ringPos + 1) & RingMask;
    }
}
