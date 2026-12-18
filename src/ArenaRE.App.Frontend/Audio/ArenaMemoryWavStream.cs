namespace ArenaRE;

/// <summary>Seekable in-memory RIFF/WAVE <see cref="IPcmStream"/> for decoded .VOC sound effects.</summary>
public class ArenaMemoryWavStream(byte[] wavBytes) : IPcmStream
{
    private long position;

    /// <inheritdoc />
    public long Length => wavBytes.Length;

    /// <inheritdoc />
    public long Position
    {
        get => position;
        set => position = Math.Clamp(value, 0, wavBytes.Length);
    }

    /// <inheritdoc />
    public bool TryRead(Span<byte> output, out int read, out string error)
    {
        error = string.Empty;
        var avail = (int)Math.Min(wavBytes.Length - position, output.Length);

        if (avail <= 0)
        {
            read = 0;
            return true;
        }

        wavBytes.AsSpan((int)position, avail).CopyTo(output);
        position += avail;
        read = avail;
        return true;
    }

    /// <inheritdoc />
    public void Dispose() { }
}
