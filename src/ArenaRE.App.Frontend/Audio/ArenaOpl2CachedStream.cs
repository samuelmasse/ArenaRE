namespace ArenaRE;

/// <summary>Seekable RIFF/WAVE <see cref="IPcmStream"/> reading from a lazily cached <see cref="ArenaOpl2CachedSong"/>.</summary>
public class ArenaOpl2CachedStream(ArenaOpl2CachedSong song) : IPcmStream
{
    private readonly long totalLength = song.TotalLength;
    private long position;

    /// <inheritdoc />
    public long Length => totalLength;

    /// <inheritdoc />
    public long Position
    {
        get => position;
        set => position = Math.Clamp(value, 0, totalLength);
    }

    /// <inheritdoc />
    public bool TryRead(Span<byte> output, out int read, out string error)
    {
        error = string.Empty;
        read = 0;

        if (position >= totalLength)
            return true;

        if (position < WavCodec.HeaderBytes)
        {
            var hdrCount = (int)Math.Min(WavCodec.HeaderBytes - position, output.Length);
            song.Header.Slice((int)position, hdrCount).CopyTo(output);
            position += hdrCount;
            read += hdrCount;
            output = output[hdrCount..];
        }

        if (output.Length == 0 || position >= totalLength)
            return true;

        var remaining = (int)Math.Min(totalLength - position, output.Length);
        var aligned = remaining & ~3;

        if (aligned <= 0)
            return true;

        song.CopyPcm(position - WavCodec.HeaderBytes, output[..aligned]);
        position += aligned;
        read += aligned;
        return true;
    }

    /// <inheritdoc />
    public void Dispose() { }
}
