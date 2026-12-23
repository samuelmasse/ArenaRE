namespace ArenaRE;

/// <summary>Synchronized playback state owned by <see cref="WinMmMidiPlayer"/>.</summary>
public struct WinMmPlaybackState
{
    public nint Handle;
    public XmiSequence? ActiveSequence;
    public int SequenceGeneration;
    public float MasterVolume;
    public bool Loop;
    public bool Disposed;
}
