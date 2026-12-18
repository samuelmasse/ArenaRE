namespace ArenaRE;

/// <summary>Decodes FLIC SS2 word-aligned delta chunks into an 8-bit indexed framebuffer.</summary>
internal static class FlcSs2Decoder
{
    internal static void Decode(ReadOnlySpan<byte> payload, Span<byte> frameBuffer, int width)
    {
        if (payload.Length < 2)
            return;

        var linesLeft = BinaryPrimitives.ReadUInt16LittleEndian(payload[..2]);
        var src = 2;
        var row = 0;

        while (linesLeft > 0 && src + 2 <= payload.Length)
        {
            var ctrl = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(src, 2));
            src += 2;

            if ((ctrl & 0xC000) == 0xC000)
            {
                row += (ushort)(0 - ctrl);
                continue;
            }

            if ((ctrl & 0xC000) == 0x8000)
            {
                var lastIdx = row * width + width - 1;

                if (lastIdx >= 0 && lastIdx < frameBuffer.Length)
                    frameBuffer[lastIdx] = (byte)(ctrl & 0xFF);

                continue;
            }

            if (ctrl == 0)
                continue;

            DecodeRow(payload, ref src, frameBuffer, row * width, ctrl);
            row++;
            linesLeft--;
        }
    }

    private static void DecodeRow(ReadOnlySpan<byte> payload, ref int src, Span<byte> frameBuffer, int rowBase, int packetCount)
    {
        var col = 0;

        for (var p = 0; p < packetCount && src + 2 <= payload.Length; p++)
        {
            col += payload[src++];
            var count = (sbyte)payload[src++];

            if (count < 0)
            {
                if (src + 2 > payload.Length)
                    break;

                var lo = payload[src++];
                var hi = payload[src++];
                var byteLen = -count * 2;
                FillWordRun(frameBuffer, rowBase + col, byteLen, lo, hi);
                col += byteLen;
            }
            else
            {
                var byteLen = count * 2;
                var remainDst = Math.Max(0, frameBuffer.Length - (rowBase + col));
                var avail = Math.Min(byteLen, Math.Min(payload.Length - src, remainDst));

                if (avail > 0)
                    payload.Slice(src, avail).CopyTo(frameBuffer.Slice(rowBase + col, avail));

                src += byteLen;
                col += byteLen;
            }
        }
    }

    private static void FillWordRun(Span<byte> frameBuffer, int dst, int remaining, byte lo, byte hi)
    {
        if (remaining > 0 && (dst & 1) != 0)
        {
            if ((uint)dst < (uint)frameBuffer.Length)
                frameBuffer[dst] = lo;

            dst++;
            remaining--;
        }

        var dwords = remaining >> 2;

        for (var d = 0; d < dwords; d++)
        {
            if ((uint)(dst + 3) < (uint)frameBuffer.Length)
            {
                frameBuffer[dst] = lo;
                frameBuffer[dst + 1] = hi;
                frameBuffer[dst + 2] = lo;
                frameBuffer[dst + 3] = hi;
            }
            else
            {
                for (var b = 0; b < 4; b++)
                {
                    if ((uint)(dst + b) < (uint)frameBuffer.Length)
                        frameBuffer[dst + b] = (b & 1) == 0 ? lo : hi;
                }
            }

            dst += 4;
        }

        var tail = remaining & 3;

        for (var t = 0; t < tail; t++)
        {
            if ((uint)dst < (uint)frameBuffer.Length)
                frameBuffer[dst] = lo;

            dst++;
        }
    }
}
