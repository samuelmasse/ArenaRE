namespace ArenaRE;

/// <summary>Parser and PCM decoder for Creative Labs .VOC sound effects (blocks 0..9).</summary>
public static class VocDecoder
{
    private const int DefaultSampleRate = 11025;

    /// <summary>Attempts to decode a .VOC byte buffer into a 16-bit mono RIFF/WAVE sound.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> data, out DecodedVocSound sound)
    {
        sound = default;

        if (data.Length < 26 || !data[..19].SequenceEqual("Creative Voice File"u8))
            return false;

        int cursor = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(20, 2));

        if (cursor < 26 || cursor >= data.Length)
            return false;

        var samples = new List<short>(data.Length);
        var sampleRate = DefaultSampleRate;
        DecodeBlocks(data, cursor, ref sampleRate, samples);

        if (samples.Count == 0)
            return false;

        var clampedRate = Math.Clamp(sampleRate, 4000, 48000);
        var span = CollectionsMarshal.AsSpan(samples);
        ConditionPcm(span, clampedRate);
        var wav = WavCodec.BuildMono16Wav(span, clampedRate);
        sound = new(clampedRate, samples.Count, wav);
        return true;
    }

    private static void DecodeBlocks(ReadOnlySpan<byte> data, int cursor, ref int sampleRate, List<short> samples)
    {
        while (cursor < data.Length)
        {
            var blockType = data[cursor++];

            if (blockType == 0 || cursor + 3 > data.Length)
                break;

            var blockLen = data[cursor] | (data[cursor + 1] << 8) | (data[cursor + 2] << 16);
            cursor += 3;
            var avail = Math.Min(blockLen, data.Length - cursor);
            var payload = data.Slice(cursor, avail);
            cursor += avail;

            switch (blockType)
            {
                case 1:
                    DecodeBlock1(payload, ref sampleRate, samples);
                    break;

                case 2:
                    AppendUnsigned8(payload, samples);
                    break;

                case 3:
                    DecodeSilence(payload, ref sampleRate, samples);
                    break;

                case 9:
                    DecodeBlock9(payload, ref sampleRate, samples);
                    break;
            }
        }
    }

    private static void ConditionPcm(Span<short> pcm, int sampleRate)
    {
        if (pcm.Length == 0)
            return;

        long sum = 0;

        for (var i = 0; i < pcm.Length; i++)
            sum += pcm[i];

        var dcOffset = (float)sum / pcm.Length;
        var smoothAlpha = sampleRate <= 13000 ? 0.78f : 1.0f;
        var prev = (pcm[0] - dcOffset) * 0.85f;
        var fadeSamples = Math.Min(16, pcm.Length / 4);

        for (var i = 0; i < pcm.Length; i++)
        {
            var centered = (pcm[i] - dcOffset) * 0.85f;
            var filtered = prev + smoothAlpha * (centered - prev);
            prev = filtered;

            if (fadeSamples > 0)
            {
                if (i < fadeSamples)
                    filtered *= (i + 1) / (float)(fadeSamples + 1);
                else if (i >= pcm.Length - fadeSamples)
                    filtered *= (pcm.Length - i) / (float)(fadeSamples + 1);
            }

            pcm[i] = (short)Math.Clamp((int)MathF.Round(filtered), -32767, 32767);
        }
    }

    private static void DecodeBlock1(ReadOnlySpan<byte> payload, ref int sampleRate, List<short> samples)
    {
        if (payload.Length < 2)
            return;

        var freqDiv = payload[0];
        var codec = payload[1];
        sampleRate = 1000000 / Math.Max(1, 256 - freqDiv);

        if (codec == 0)
            AppendUnsigned8(payload[2..], samples);
    }

    private static void DecodeSilence(ReadOnlySpan<byte> payload, ref int sampleRate, List<short> samples)
    {
        if (payload.Length < 3)
            return;

        var count = BinaryPrimitives.ReadUInt16LittleEndian(payload[..2]) + 1;
        var freqDiv = payload[2];
        sampleRate = 1000000 / Math.Max(1, 256 - freqDiv);
        var clamped = Math.Min(count, 44100);

        for (var i = 0; i < clamped; i++)
            samples.Add(0);
    }

    private static void DecodeBlock9(ReadOnlySpan<byte> payload, ref int sampleRate, List<short> samples)
    {
        if (payload.Length < 12)
            return;

        sampleRate = (int)BinaryPrimitives.ReadUInt32LittleEndian(payload[..4]);
        int bits = payload[4];
        int channels = Math.Max(1, (int)payload[5]);
        var format = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(6, 2));
        var pcm = payload[12..];

        if (format == 0 && bits == 8)
            AppendUnsigned8Strided(pcm, channels, samples);
        else if (format == 4 && bits == 16)
            AppendSigned16Strided(pcm, channels, samples);
    }

    private static void AppendUnsigned8(ReadOnlySpan<byte> bytes, List<short> dst)
    {
        for (var i = 0; i < bytes.Length; i++)
            dst.Add((short)((bytes[i] - 128) << 8));
    }

    private static void AppendUnsigned8Strided(ReadOnlySpan<byte> bytes, int channels, List<short> dst)
    {
        for (var i = 0; i + channels <= bytes.Length; i += channels)
            dst.Add((short)((bytes[i] - 128) << 8));
    }

    private static void AppendSigned16Strided(ReadOnlySpan<byte> bytes, int channels, List<short> dst)
    {
        var stride = channels * 2;

        for (var i = 0; i + stride <= bytes.Length; i += stride)
            dst.Add(BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(i, 2)));
    }
}
