namespace ArenaRE;

/// <summary>Okumura adaptive-Huffman LZHUF decompressor matching ACD.EXE segment 3065.</summary>
public static class LzhufCodec
{
    private const int RingSize = 4096;
    private const int RingMask = RingSize - 1;
    private const int MaxMatchLength = 60;
    private const int MatchThreshold = 2;
    private const int RingInitialPos = RingSize - MaxMatchLength;
    private const byte RingFillByte = 0x20;
    private const int NumSymbols = 256 - MatchThreshold + MaxMatchLength;
    private const int TreeSize = NumSymbols * 2 - 1;
    private const int RootIndex = TreeSize - 1;
    private const ushort MaxFreq = 0x8000;
    private const ushort FreqSentinel = 0xFFFF;
    private const ushort EofSentinel = 0xFFFF;

    private static readonly byte[] PositionCodeTable =
    [
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01,
        0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02, 0x02,
        0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03,
        0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05,
        0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07,
        0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x09, 0x09, 0x09, 0x09, 0x09, 0x09, 0x09, 0x09,
        0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0B, 0x0B, 0x0B, 0x0B, 0x0B, 0x0B, 0x0B, 0x0B,
        0x0C, 0x0C, 0x0C, 0x0C, 0x0D, 0x0D, 0x0D, 0x0D, 0x0E, 0x0E, 0x0E, 0x0E, 0x0F, 0x0F, 0x0F, 0x0F,
        0x10, 0x10, 0x10, 0x10, 0x11, 0x11, 0x11, 0x11, 0x12, 0x12, 0x12, 0x12, 0x13, 0x13, 0x13, 0x13,
        0x14, 0x14, 0x14, 0x14, 0x15, 0x15, 0x15, 0x15, 0x16, 0x16, 0x16, 0x16, 0x17, 0x17, 0x17, 0x17,
        0x18, 0x18, 0x19, 0x19, 0x1A, 0x1A, 0x1B, 0x1B, 0x1C, 0x1C, 0x1D, 0x1D, 0x1E, 0x1E, 0x1F, 0x1F,
        0x20, 0x20, 0x21, 0x21, 0x22, 0x22, 0x23, 0x23, 0x24, 0x24, 0x25, 0x25, 0x26, 0x26, 0x27, 0x27,
        0x28, 0x28, 0x29, 0x29, 0x2A, 0x2A, 0x2B, 0x2B, 0x2C, 0x2C, 0x2D, 0x2D, 0x2E, 0x2E, 0x2F, 0x2F,
        0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x3B, 0x3C, 0x3D, 0x3E, 0x3F,
    ];

    private static readonly byte[] PositionLenTable =
    [
        0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03,
        0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03,
        0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04,
        0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04,
        0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04,
        0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05,
        0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05,
        0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05,
        0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05,
        0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06,
        0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06,
        0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x06,
        0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07,
        0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07,
        0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07, 0x07,
        0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08,
    ];

    /// <summary>Decompresses a length-prefixed LZHUF stream (2-byte LE expected output size + bitstream).</summary>
    public static byte[] Decompress(ReadOnlySpan<byte> compressed) => Decompress(compressed, []);

    /// <summary>Decompresses a length-prefixed LZHUF stream and optionally copies the trailing tree window bytes.</summary>
    public static byte[] Decompress(ReadOnlySpan<byte> compressed, Span<byte> outTreeTailWindow)
    {
        if (compressed.Length < 2)
            return [];

        var expectedSize = BinaryPrimitives.ReadUInt16LittleEndian(compressed[..2]);

        if (expectedSize == 0)
            return [];

        return DecompressPayload(compressed[2..], expectedSize, outTreeTailWindow);
    }

    /// <summary>Decompresses an LZHUF bitstream without its leading size word into <paramref name="expectedSize"/> bytes.</summary>
    public static byte[] DecompressPayload(ReadOnlySpan<byte> payload, int expectedSize) =>
        DecompressPayload(payload, expectedSize, []);

    /// <summary>Decompresses an LZHUF bitstream without its leading size word and optionally copies the trailing tree window.</summary>
    public static byte[] DecompressPayload(ReadOnlySpan<byte> payload, int expectedSize, Span<byte> outTreeTailWindow)
    {
        if (expectedSize <= 0)
            return [];

        var stream = new BitStream(payload);
        var tree = new HuffmanTree();
        tree.Init();

        Span<byte> ring = stackalloc byte[RingSize];
        ring[..RingInitialPos].Fill(RingFillByte);

        var output = new List<byte>(expectedSize);
        var ringPos = RingInitialPos;

        while (output.Count < expectedSize)
        {
            var symbol = DecodeChar(ref tree, ref stream);

            if (symbol < 0x100)
            {
                var literal = (byte)symbol;
                output.Add(literal);
                ring[ringPos] = literal;
                ringPos = (ringPos + 1) & RingMask;
            }
            else
            {
                var distance = DecodePosition(ref stream);
                var matchStart = (ringPos - distance - 1) & RingMask;
                var matchLen = symbol - 253;

                for (var step = 0; step < matchLen; step++)
                {
                    var copied = ring[(matchStart + step) & RingMask];
                    output.Add(copied);
                    ring[ringPos] = copied;
                    ringPos = (ringPos + 1) & RingMask;
                }
            }
        }

        if (outTreeTailWindow.Length >= 16 && tree.Son != null)
        {
            const int TailStartNode = 591;

            for (var i = 0; i < 8; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(outTreeTailWindow.Slice(i * 2, 2), tree.Son[TailStartNode + i]);
        }

        return [.. output];
    }

    private static int DecodeChar(ref HuffmanTree tree, ref BitStream stream)
    {
        int node = tree.Son[RootIndex];

        while (node < TreeSize)
        {
            node += stream.ReadBit();
            node = tree.Son[node];
        }

        var symbol = node - TreeSize;
        tree.Update(symbol);
        return symbol;
    }

    private static int DecodePosition(ref BitStream stream)
    {
        var leadByte = stream.ReadByte();
        var tableIdx = leadByte & 0xFF;
        var highBits = PositionCodeTable[tableIdx] << 6;
        var extraBits = PositionLenTable[tableIdx] - 2;
        var lowAcc = leadByte;

        while (extraBits > 0)
        {
            extraBits--;
            lowAcc = (lowAcc << 1) + stream.ReadBit();
        }

        return highBits | (lowAcc & 0x3F);
    }

    private ref struct BitStream(ReadOnlySpan<byte> input)
    {
        private readonly ReadOnlySpan<byte> input = input;
        private int cursor;
        private ushort bitBuffer;
        private byte bitCount;

        public int ReadBit()
        {
            Fill(true);
            var top = bitBuffer;
            bitBuffer = (ushort)(top << 1);
            bitCount--;
            return (top >> 15) & 1;
        }

        public int ReadByte()
        {
            Fill(false);
            var top = bitBuffer;
            bitBuffer = (ushort)(top << 8);
            bitCount -= 8;
            return top >> 8;
        }

        private void Fill(bool zeroOnEof)
        {
            while (bitCount <= 8)
            {
                ushort raw = cursor < input.Length ? input[cursor++] : EofSentinel;

                if (zeroOnEof && (short)raw < 0)
                    raw = 0;

                var shift = 8 - bitCount;
                bitBuffer = (ushort)(bitBuffer | (ushort)(raw << shift));
                bitCount += 8;
            }
        }
    }

    private struct HuffmanTree
    {
        public ushort[] Freq;
        public ushort[] Son;
        public ushort[] Parent;

        public void Init()
        {
            Freq = new ushort[TreeSize + 1];
            Son = new ushort[TreeSize];
            Parent = new ushort[TreeSize + NumSymbols];

            for (var sym = 0; sym < NumSymbols; sym++)
            {
                Freq[sym] = 1;
                Son[sym] = (ushort)(sym + TreeSize);
                Parent[sym + TreeSize] = (ushort)sym;
            }

            var child = 0;

            for (var node = NumSymbols; node <= RootIndex; node++)
            {
                Freq[node] = (ushort)(Freq[child] + Freq[child + 1]);
                Son[node] = (ushort)child;
                Parent[child + 1] = (ushort)node;
                Parent[child] = (ushort)node;
                child += 2;
            }

            Freq[TreeSize] = FreqSentinel;
            Parent[RootIndex] = 0;
        }

        public void Update(int symbol)
        {
            if (Freq[RootIndex] == MaxFreq)
                Rebuild();

            int node = Parent[symbol + TreeSize];

            do
            {
                var newFreq = (ushort)(Freq[node] + 1);
                Freq[node] = newFreq;
                var swapIdx = node + 1;

                if (Freq[swapIdx] < newFreq)
                {
                    while (swapIdx < TreeSize && Freq[swapIdx + 1] < newFreq)
                        swapIdx++;

                    Freq[node] = Freq[swapIdx];
                    Freq[swapIdx] = newFreq;

                    var movedSon = Son[node];
                    Parent[movedSon] = (ushort)swapIdx;

                    if (movedSon < TreeSize)
                        Parent[movedSon + 1] = (ushort)swapIdx;

                    var displacedSon = Son[swapIdx];
                    Son[swapIdx] = movedSon;
                    Parent[displacedSon] = (ushort)node;

                    if (displacedSon < TreeSize)
                        Parent[displacedSon + 1] = (ushort)node;

                    Son[node] = displacedSon;
                    node = swapIdx;
                }

                node = Parent[node];
            } while (node != 0);
        }

        private void Rebuild()
        {
            var leafDst = 0;

            for (var idx = 0; idx < TreeSize; idx++)
            {
                var child = Son[idx];

                if (child >= TreeSize)
                {
                    Freq[leafDst] = (ushort)((Freq[idx] + 1) >> 1);
                    Son[leafDst] = child;
                    leafDst++;
                }
            }

            var mergeChild = 0;

            for (var node = NumSymbols; node < TreeSize; node++)
            {
                var sumFreq = (ushort)(Freq[mergeChild] + Freq[mergeChild + 1]);
                Freq[node] = sumFreq;
                var insertIdx = node;

                while (insertIdx > 0 && Freq[insertIdx - 1] > sumFreq)
                    insertIdx--;

                for (var pos = node; pos > insertIdx; pos--)
                {
                    Freq[pos] = Freq[pos - 1];
                    Son[pos] = Son[pos - 1];
                }

                Freq[insertIdx] = sumFreq;
                Son[insertIdx] = (ushort)mergeChild;
                mergeChild += 2;
            }

            for (var idx = 0; idx < TreeSize; idx++)
            {
                var childNode = Son[idx];

                if (childNode >= TreeSize)
                    Parent[childNode] = (ushort)idx;
                else
                {
                    Parent[childNode + 1] = (ushort)idx;
                    Parent[childNode] = (ushort)idx;
                }
            }
        }
    }
}
