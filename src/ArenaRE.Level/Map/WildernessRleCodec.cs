namespace ArenaRE;

/// <summary>Arena word-RLE compression codec used when exporting 64x64 wilderness blocks.</summary>
public static class WildernessRleCodec
{
    /// <summary>Compresses a 16-bit word buffer using Arena's word-RLE format with zero initial previous word.</summary>
    public static byte[] Compress(ReadOnlySpan<ushort> words) => Compress(words, 0);

    /// <summary>Compresses a 16-bit word buffer using Arena's word-RLE format.</summary>
    public static byte[] Compress(ReadOnlySpan<ushort> words, ushort initialPrev)
    {
        var output = new List<ushort>(words.Length / 2 + 16);
        var headerCount = (ushort)words.Length;
        output.Add(headerCount);

        if (words.IsEmpty)
            return WriteWordsLittleEndian(output);

        var srcIdx = 0;
        var runMode = 0;
        var litStart = 0;
        var prevWord = initialPrev;
        ushort runCount = 1;

        while (srcIdx < words.Length)
        {
            runCount = 1;
            var curWord = words[srcIdx++];
            var lookahead = srcIdx < words.Length ? words[srcIdx] : headerCount;

            if (lookahead != curWord)
            {
                litStart = srcIdx - 1;
                runMode = 1;
            }
            else runMode = 2;

            if (ScanRun(words, ref srcIdx, runMode, litStart, ref prevWord, ref curWord, ref runCount, output))
                break;
        }

        EmitRun(words, runMode, litStart, prevWord, runCount, output);
        return WriteWordsLittleEndian(output);
    }

    private static bool ScanRun(
        ReadOnlySpan<ushort> words,
        ref int srcIdx,
        int runMode,
        int litStart,
        ref ushort prevWord,
        ref ushort curWord,
        ref ushort runCount,
        List<ushort> output)
    {
        while (true)
        {
            if (srcIdx >= words.Length)
                return true;

            prevWord = curWord;
            curWord = words[srcIdx++];

            if (curWord != prevWord)
            {
                if (runMode == 1)
                {
                    runCount++;
                    continue;
                }

                EmitRun(words, 2, litStart, prevWord, runCount, output);
            }
            else
            {
                if (runMode == 2)
                {
                    runCount++;
                    continue;
                }

                EmitRun(words, 1, litStart, prevWord, runCount, output);
            }

            srcIdx--;
            return false;
        }
    }

    private static void EmitRun(
        ReadOnlySpan<ushort> words,
        int runMode,
        int litStart,
        ushort prevWord,
        ushort runCount,
        List<ushort> output)
    {
        if (runMode == 2)
        {
            output.Add((ushort)(0u - runCount));
            output.Add(prevWord);
            return;
        }

        output.Add(runCount);

        for (var idx = 0; idx < runCount; idx++)
            output.Add(words[litStart + idx]);
    }

    private static byte[] WriteWordsLittleEndian(List<ushort> words)
    {
        var bytes = new byte[words.Count * 2];

        for (var i = 0; i < words.Count; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2, 2), words[i]);

        return bytes;
    }
}
