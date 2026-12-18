namespace ArenaRE;

/// <summary>RIFF/WAVE PCM header writer shared by VOC decoders and live OPL2 PCM streams.</summary>
public static class WavCodec
{
    public const int HeaderBytes = 44;

    /// <summary>Writes a 44-byte canonical PCM RIFF/WAVE header into <paramref name="dst"/>.</summary>
    public static void WriteHeader(Span<byte> dst, int sampleRate, int channels, int bitsPerSample, int dataBytes)
    {
        var byteRate = sampleRate * channels * (bitsPerSample / 8);
        var blockAlign = (ushort)(channels * (bitsPerSample / 8));
        "RIFF"u8.CopyTo(dst[..4]);
        BinaryPrimitives.WriteInt32LittleEndian(dst.Slice(4, 4), 36 + dataBytes);
        "WAVE"u8.CopyTo(dst.Slice(8, 4));
        "fmt "u8.CopyTo(dst.Slice(12, 4));
        BinaryPrimitives.WriteInt32LittleEndian(dst.Slice(16, 4), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(20, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(22, 2), (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(dst.Slice(24, 4), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(dst.Slice(28, 4), byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(32, 2), blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(34, 2), (ushort)bitsPerSample);
        "data"u8.CopyTo(dst.Slice(36, 4));
        BinaryPrimitives.WriteInt32LittleEndian(dst.Slice(40, 4), dataBytes);
    }

    /// <summary>Builds a complete mono 16-bit signed PCM RIFF/WAVE buffer from <paramref name="samples"/>.</summary>
    public static byte[] BuildMono16Wav(ReadOnlySpan<short> samples, int sampleRate)
    {
        var dataBytes = samples.Length * 2;
        var wav = new byte[HeaderBytes + dataBytes];
        WriteHeader(wav, sampleRate, 1, 16, dataBytes);

        for (var i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(HeaderBytes + i * 2, 2), samples[i]);

        return wav;
    }
}
