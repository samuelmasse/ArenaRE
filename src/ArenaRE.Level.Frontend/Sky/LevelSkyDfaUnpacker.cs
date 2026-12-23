namespace ArenaRE;

/// <summary>Decodes raw animated delta-frame assets into 8-bit indexed pixel buffers.</summary>
public static class LevelSkyDfaUnpacker
{
    /// <summary>Unpacks the base RLE frame and applies the target delta frame chunk into <paramref name="dest"/>.</summary>
    public static ushort UnpackDfaFrame(ReadOnlySpan<byte> dfaBytes, ushort frameIndex, Span<byte> dest)
    {
        if (dfaBytes.Length < LevelSkyConstants.DfaHeaderBytes + 2)
            return 0;

        var frameCount = BinaryPrimitives.ReadUInt16LittleEndian(dfaBytes[..2]);

        if (frameCount <= frameIndex)
            return frameCount;

        var chunkOff = LevelSkyConstants.DfaHeaderBytes;
        UnpackDfaBaseRle(dfaBytes[chunkOff..], dest);

        if (frameIndex != 0)
        {
            for (var step = 0; step < frameIndex; step++)
            {
                if (chunkOff + 2 > dfaBytes.Length)
                    return frameCount;

                var chunkLen = BinaryPrimitives.ReadUInt16LittleEndian(dfaBytes.Slice(chunkOff, 2));
                chunkOff += chunkLen + 2;
            }

            if (chunkOff + 4 <= dfaBytes.Length)
                ApplyDfaDeltaChunk(dfaBytes[chunkOff..], dest);
        }

        return 0;
    }

    private static void UnpackDfaBaseRle(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        if (src.Length < 2)
            return;

        var remaining = BinaryPrimitives.ReadUInt16LittleEndian(src[..2]);
        var srcOff = 2;
        var dstOff = 0;
        var guard = 0;

        while (remaining != 0 && srcOff < src.Length && guard < 0x20000)
        {
            guard++;
            var ctrl = src[srcOff++];

            if ((ctrl & 0x80) == 0)
            {
                var runLen = ctrl + 1;
                CopyLiteralRun(src, dst, runLen, ref srcOff, ref dstOff);
                remaining = (ushort)(remaining - 1 - runLen);
            }
            else
            {
                if (srcOff >= src.Length)
                    break;

                FillRepeatedRun(dst, src[srcOff++], (ctrl & 0x7F) + 1, ref dstOff);
                remaining = (ushort)(remaining - 2);
            }
        }
    }

    private static void CopyLiteralRun(ReadOnlySpan<byte> src, Span<byte> dst, int runLen, ref int srcOff, ref int dstOff)
    {
        for (var i = 0; i < runLen && srcOff < src.Length; i++)
        {
            var px = src[srcOff++];

            if (dstOff < dst.Length)
                dst[dstOff] = px;

            dstOff++;
        }
    }

    private static void FillRepeatedRun(Span<byte> dst, byte px, int runLen, ref int dstOff)
    {
        for (var i = 0; i < runLen; i++)
        {
            if (dstOff < dst.Length)
                dst[dstOff] = px;

            dstOff++;
        }
    }

    private static void ApplyDfaDeltaChunk(ReadOnlySpan<byte> chunk, Span<byte> dst)
    {
        if (chunk.Length < 4)
            return;

        var patchCount = BinaryPrimitives.ReadUInt16LittleEndian(chunk.Slice(2, 2));
        var srcOff = 4;

        for (var patch = 0; patch < patchCount; patch++)
        {
            if (srcOff + 4 > chunk.Length)
                break;

            var dstDelta = BinaryPrimitives.ReadUInt16LittleEndian(chunk.Slice(srcOff, 2));
            var copyLen = BinaryPrimitives.ReadUInt16LittleEndian(chunk.Slice(srcOff + 2, 2));
            srcOff += 4;
            var curDst = (int)dstDelta;

            for (var i = 0; i < copyLen && srcOff < chunk.Length; i++)
            {
                var px = chunk[srcOff++];

                if ((uint)curDst < (uint)dst.Length)
                    dst[curDst] = px;

                curDst++;
            }
        }
    }
}
