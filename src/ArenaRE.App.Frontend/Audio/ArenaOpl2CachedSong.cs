namespace ArenaRE;

/// <summary>
/// Thread-safe lazily synthesized RIFF/WAVE PCM cache for one deterministic YM3812 OPL2 song,
/// rendering 1-second stereo chunks on first demand and serving subsequent loops and readers lock-free.
/// </summary>
public class ArenaOpl2CachedSong
{
    private const int ChunkBytes = Opl2Synth.DefaultSampleRate * 4;

    private readonly Lock renderLock = new();
    private readonly byte[] header;
    private readonly long totalPcmBytes;
    private readonly byte[]?[] chunks;
    private Opl2Synth? synth;
    private int renderedChunks;

    /// <summary>Gets the 44-byte RIFF/WAVE header bytes for this song.</summary>
    public ReadOnlySpan<byte> Header => header;

    /// <summary>Gets the total RIFF/WAVE byte length including header and PCM payload.</summary>
    public long TotalLength => WavCodec.HeaderBytes + totalPcmBytes;

    /// <summary>Creates a lazy OPL2 PCM cache backed by <paramref name="synth"/>.</summary>
    public ArenaOpl2CachedSong(Opl2Synth synth)
    {
        this.synth = synth;
        totalPcmBytes = (long)synth.TotalFrames * 4;
        header = BuildHeader(synth);
        var chunkCount = totalPcmBytes > 0 ? (int)((totalPcmBytes + ChunkBytes - 1) / ChunkBytes) : 0;
        chunks = new byte[chunkCount][];
    }

    /// <summary>Copies <paramref name="destination"/> bytes of PCM starting at byte offset <paramref name="pcmOffset"/>.</summary>
    public void CopyPcm(long pcmOffset, Span<byte> destination)
    {
        var remaining = destination.Length;
        var dstPos = 0;
        var srcPos = pcmOffset;

        while (remaining > 0)
        {
            var chunkIndex = (int)(srcPos / ChunkBytes);
            var chunkOffset = (int)(srcPos - ((long)chunkIndex * ChunkBytes));
            var chunk = GetOrRenderChunk(chunkIndex);
            var toCopy = Math.Min(remaining, chunk.Length - chunkOffset);
            chunk.AsSpan(chunkOffset, toCopy).CopyTo(destination.Slice(dstPos, toCopy));
            srcPos += toCopy;
            dstPos += toCopy;
            remaining -= toCopy;
        }
    }

    private byte[] GetOrRenderChunk(int chunkIndex)
    {
        if (chunkIndex < Volatile.Read(ref renderedChunks))
            return chunks[chunkIndex]!;

        lock (renderLock)
        {
            while (renderedChunks <= chunkIndex)
            {
                var nextIdx = renderedChunks;
                var startByte = (long)nextIdx * ChunkBytes;
                var len = (int)Math.Min(ChunkBytes, totalPcmBytes - startByte);
                var buf = new byte[len];
                synth!.RenderFrames(buf);
                chunks[nextIdx] = buf;
                Volatile.Write(ref renderedChunks, nextIdx + 1);
            }

            if (renderedChunks >= chunks.Length)
                synth = null;

            return chunks[chunkIndex]!;
        }
    }

    private static byte[] BuildHeader(Opl2Synth synth)
    {
        var bytes = new byte[WavCodec.HeaderBytes];
        WavCodec.WriteHeader(bytes, synth.SampleRate, 2, 16, synth.TotalFrames * 4);
        return bytes;
    }
}
