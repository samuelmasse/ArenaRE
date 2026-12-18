namespace ArenaRE;

/// <summary>Arena byte-run and word-run RLE decompressors matching ACD.EXE.</summary>
public static class RleCodec
{
    /// <summary>Decompresses a flat type-1 byte-run RLE stream into <paramref name="destination"/>.</summary>
    public static int DecompressType1(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        var srcPos = 0;
        var dstPos = 0;

        while (dstPos < destination.Length && srcPos < source.Length)
        {
            var ctrl = source[srcPos++];
            var runLen = (ctrl & 0x7F) + 1;

            if ((ctrl & 0x80) == 0)
            {
                var copyLen = Math.Min(runLen, Math.Min(source.Length - srcPos, destination.Length - dstPos));
                source.Slice(srcPos, copyLen).CopyTo(destination.Slice(dstPos, copyLen));
                srcPos += runLen;
                dstPos += copyLen;
            }
            else
            {
                if (srcPos >= source.Length)
                    break;

                var fill = source[srcPos++];
                var fillLen = Math.Min(runLen, destination.Length - dstPos);
                destination.Slice(dstPos, fillLen).Fill(fill);
                dstPos += fillLen;
            }
        }

        return dstPos;
    }

    /// <summary>Decompresses a row-aligned type-2 byte-run RLE image into <paramref name="destination"/>.</summary>
    public static int DecompressType2(ReadOnlySpan<byte> source, int width, int height, Span<byte> destination)
    {
        var srcPos = 0;
        var dstPos = 0;

        for (var row = 0; row < height; row++)
        {
            var remWidth = width;

            while (remWidth > 0 && srcPos < source.Length)
            {
                var ctrl = source[srcPos++];
                var runLen = (ctrl & 0x7F) + 1;
                var clamped = Math.Min(runLen, remWidth);

                if ((ctrl & 0x80) == 0)
                {
                    var avail = Math.Min(clamped, source.Length - srcPos);
                    source.Slice(srcPos, avail).CopyTo(destination.Slice(dstPos, avail));
                    srcPos += runLen;
                }
                else
                {
                    if (srcPos >= source.Length)
                        break;

                    var fill = source[srcPos++];
                    destination.Slice(dstPos, clamped).Fill(fill);
                }

                dstPos += clamped;
                remWidth -= clamped;
            }
        }

        return dstPos;
    }

    /// <summary>Decompresses a source-byte-counted DFA/CFA keyframe RLE stream.</summary>
    public static int DecompressCountedSource(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        var srcPos = 0;
        var dstPos = 0;

        while (srcPos < source.Length && dstPos < destination.Length)
        {
            var ctrl = source[srcPos++];

            if ((ctrl & 0x80) == 0)
            {
                var count = ctrl + 1;
                var avail = Math.Min(count, Math.Min(source.Length - srcPos, destination.Length - dstPos));
                source.Slice(srcPos, avail).CopyTo(destination.Slice(dstPos, avail));
                srcPos += count;
                dstPos += avail;
            }
            else
            {
                if (srcPos >= source.Length)
                    break;

                var count = (ctrl & 0x7F) + 1;
                var fill = source[srcPos++];
                var avail = Math.Min(count, destination.Length - dstPos);
                destination.Slice(dstPos, avail).Fill(fill);
                dstPos += avail;
            }
        }

        return dstPos;
    }

    /// <summary>Decompresses a 16-bit word-header RLE stream.</summary>
    public static byte[] DecompressWordRuns(ReadOnlySpan<byte> source)
    {
        if (source.Length < 2)
            return [];

        var totalBytes = BinaryPrimitives.ReadUInt16LittleEndian(source[..2]);

        if (totalBytes == 0)
            return [];

        var output = new byte[totalBytes];
        var srcPos = 2;
        var dstPos = 0;

        while (dstPos < totalBytes && srcPos + 2 <= source.Length)
        {
            var ctrl = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(srcPos, 2));
            srcPos += 2;

            if ((ctrl & 0x8000) != 0)
            {
                var runLen = (ushort)(0 - ctrl);

                if (srcPos >= source.Length)
                    break;

                var fill = source[srcPos++];
                var clamped = Math.Min(runLen, totalBytes - dstPos);
                output.AsSpan(dstPos, clamped).Fill(fill);
                dstPos += clamped;
            }
            else
            {
                var clamped = Math.Min(ctrl, Math.Min(source.Length - srcPos, totalBytes - dstPos));
                source.Slice(srcPos, clamped).CopyTo(output.AsSpan(dstPos, clamped));
                srcPos += ctrl;
                dstPos += clamped;
            }
        }

        return output;
    }

    /// <summary>Decompresses a 16-bit signed-count RLE word stream (.RMD wilderness chunks) into <paramref name="destination"/>.</summary>
    public static int DecompressRleWords(ReadOnlySpan<byte> source, Span<ushort> destination)
    {
        var srcPos = 0;
        var dstPos = 0;

        while (dstPos < destination.Length && srcPos + 2 <= source.Length)
        {
            var ctrl = BinaryPrimitives.ReadInt16LittleEndian(source.Slice(srcPos, 2));
            srcPos += 2;

            if (ctrl > 0)
            {
                for (var i = 0; i < ctrl && dstPos < destination.Length && srcPos + 2 <= source.Length; i++)
                {
                    destination[dstPos++] = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(srcPos, 2));
                    srcPos += 2;
                }
            }
            else if (ctrl < 0)
            {
                if (srcPos + 2 > source.Length)
                    break;

                var value = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(srcPos, 2));
                srcPos += 2;
                var count = Math.Min(-ctrl, destination.Length - dstPos);
                destination.Slice(dstPos, count).Fill(value);
                dstPos += count;
            }
        }

        return dstPos;
    }
}
