using System.Security.Cryptography;

namespace ArenaRE;

/// <summary>Pure-C# PKLITE v1.12 -e unpacker for verified Elder Scrolls: Arena CD-ROM v1.07 executables.</summary>
public static class PkLiteUnpacker
{
    private const int StubBaseOffset = 0xA4;
    private const int CompressedStartOffset = 0x2F0;
    private const int LengthTable0 = 0x20E;
    private const int LengthTable1 = 0x219;
    private const int LengthTable2 = 0x224;
    private const int DistanceTable = 0x234;

    /// <summary>Loads, SHA-256 verifies, and unpacks <paramref name="exePath"/>.</summary>
    public static AcdImage LoadVerified(string exePath) => UnpackVerified(File.ReadAllBytes(exePath));

    /// <summary>Computes the uppercase SHA-256 hex digest of <paramref name="data"/>.</summary>
    public static string ComputeSha256Hex(ReadOnlySpan<byte> data) => Convert.ToHexString(SHA256.HashData(data));

    /// <summary>Verifies both packed and unpacked SHA-256 digests and returns the unpacked image.</summary>
    public static AcdImage UnpackVerified(ReadOnlySpan<byte> packedExe)
    {
        var packedHash = ComputeSha256Hex(packedExe);

        if (!packedHash.Equals(AcdImage.ExpectedPackedSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(
                $"ACD.EXE packed SHA-256 mismatch: expected {AcdImage.ExpectedPackedSha256}, got {packedHash}.");

        var image = Unpack(packedExe);
        var unpackedHash = ComputeSha256Hex(image.Bytes);

        if (!unpackedHash.Equals(AcdImage.ExpectedUnpackedSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(
                $"ACD.EXE unpacked SHA-256 mismatch: expected {AcdImage.ExpectedUnpackedSha256}, got {unpackedHash}.");

        return image;
    }

    /// <summary>Unpacks a PKLITE v1.12 -e executable payload and relocation stream.</summary>
    public static AcdImage Unpack(ReadOnlySpan<byte> packedExe)
    {
        ValidateHeader(packedExe);
        var reader = new BitReader(packedExe, CompressedStartOffset);
        var output = new List<byte>(AcdImage.ExpectedUnpackedLength);
        DecompressBody(packedExe, ref reader, output);
        var relocs = ReadRelocations(ref reader);
        var initSs = reader.ReadU16();
        var initSp = reader.ReadU16();
        var initCs = reader.ReadU16();
        var initIp = reader.ReadU16();
        return new([.. output], relocs, initSs, initSp, initCs, initIp);
    }

    private static void ValidateHeader(ReadOnlySpan<byte> packedExe)
    {
        if (packedExe.Length < CompressedStartOffset + 16)
            throw new InvalidDataException("Input file is too small to be a PKLITE v1.12 -e executable.");

        if (packedExe[0] != (byte)'M' || packedExe[1] != (byte)'Z')
            throw new InvalidDataException("Input executable does not begin with an MZ header.");

        if (!packedExe.Slice(0x1E, 6).SequenceEqual("PKLITE"u8))
            throw new InvalidDataException("Input executable does not carry a PKLITE header signature.");

        if (packedExe[0x1C] != 0x0C || packedExe[0x1D] != 0x31)
            throw new InvalidDataException("Unsupported PKLITE version/flags (expected v1.12 large+extra: 0x0C 0x31).");
    }

    private static void DecompressBody(ReadOnlySpan<byte> packedExe, ref BitReader reader, List<byte> output)
    {
        while (true)
        {
            if (reader.NextBit() == 0)
            {
                output.Add((byte)(reader.ReadU8() ^ reader.BitsLeft));
                continue;
            }

            var matchLen = DecodeMatchLength(packedExe, ref reader);

            if (matchLen == 0x19)
            {
                var extra = reader.ReadU8();

                if (extra == 0xFF)
                    break;

                if (extra == 0xFE)
                    continue;

                matchLen = extra + 0x19;
            }

            var distance = DecodeDistance(packedExe, ref reader, matchLen);

            if (distance == 0 || distance > output.Count)
                throw new InvalidDataException(
                    $"Corrupt PKLITE back-reference distance {distance} at output offset {output.Count}.");

            var copyPos = output.Count - distance;

            for (var i = 0; i < matchLen; i++)
                output.Add(output[copyPos++]);
        }
    }

    private static int DecodeMatchLength(ReadOnlySpan<byte> packedExe, ref BitReader reader)
    {
        var code = (reader.NextBit() << 1) | reader.NextBit();

        if (code >= 2)
            return code;

        code = (code << 1) | reader.NextBit();

        if (code == 0)
            return TableByte(packedExe, LengthTable0, code);

        code = (code << 1) | reader.NextBit();

        if (code < 5)
            return TableByte(packedExe, LengthTable0, code);

        code = (code << 1) | reader.NextBit();

        if (code <= 12)
            return TableByte(packedExe, LengthTable0, code);

        code = ((code & 3) << 1) | reader.NextBit();

        if (code < 5)
            return TableByte(packedExe, LengthTable1, code);

        code = (code << 1) | reader.NextBit();

        if (code <= 12)
            return TableByte(packedExe, LengthTable1, code);

        code = ((code & 3) << 1) | reader.NextBit();
        return code < 5
            ? TableByte(packedExe, LengthTable2, code)
            : TableByte(packedExe, LengthTable2, (code << 1) | reader.NextBit());
    }

    private static int DecodeDistance(ReadOnlySpan<byte> packedExe, ref BitReader reader, int matchLen)
    {
        var highDist = 0;

        if (matchLen != 2 && reader.NextBit() == 0)
            highDist = DecodeHighDistance(packedExe, ref reader);

        return (highDist << 8) | reader.ReadU8();
    }

    private static int DecodeHighDistance(ReadOnlySpan<byte> packedExe, ref BitReader reader)
    {
        var distCode = (reader.NextBit() << 2) | (reader.NextBit() << 1) | reader.NextBit();

        if (distCode < 2)
            return TableByte(packedExe, DistanceTable, distCode);

        distCode = (distCode << 1) | reader.NextBit();

        if (distCode < 8)
            return TableByte(packedExe, DistanceTable, distCode);

        distCode = (distCode << 1) | reader.NextBit();

        if (distCode < 0x17)
            return TableByte(packedExe, DistanceTable, distCode);

        distCode = (distCode << 1) | reader.NextBit();
        return distCode & 0xDF;
    }

    private static List<AcdRelocation> ReadRelocations(ref BitReader reader)
    {
        var relocs = new List<AcdRelocation>(4096);
        ushort relocSeg = 0;

        while (true)
        {
            var count = reader.ReadU16();

            if (count == 0xFFFF)
                break;

            for (var i = 0; i < count; i++)
                relocs.Add(new(relocSeg, reader.ReadU16()));

            relocSeg = (ushort)(relocSeg + 0x0FFF);
        }

        return relocs;
    }

    private static byte TableByte(ReadOnlySpan<byte> packedExe, int stubOff, int index) =>
        packedExe[StubBaseOffset + stubOff + index];

    private ref struct BitReader
    {
        private readonly ReadOnlySpan<byte> data;
        private int cursor;
        private ushort bitBuf;
        private byte bitsLeft;

        public byte BitsLeft => bitsLeft;

        public BitReader(ReadOnlySpan<byte> data, int startOffset)
        {
            this.data = data;
            cursor = startOffset;
            bitBuf = 0;
            bitsLeft = 16;
            bitBuf = ReadU16();
        }

        public ushort ReadU16()
        {
            if (cursor + 2 > data.Length)
                throw new InvalidDataException("Unexpected EOF reading 16-bit word from PKLITE stream.");

            var value = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(cursor, 2));
            cursor += 2;
            return value;
        }

        public byte ReadU8()
        {
            if (cursor >= data.Length)
                throw new InvalidDataException("Unexpected EOF reading byte from PKLITE stream.");

            return data[cursor++];
        }

        public int NextBit()
        {
            var bit = bitBuf & 1;
            bitBuf >>= 1;
            bitsLeft--;

            if (bitsLeft == 0)
            {
                bitBuf = ReadU16();
                bitsLeft = 16;
            }

            return bit;
        }
    }
}
