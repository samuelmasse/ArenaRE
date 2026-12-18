namespace ArenaRE;

/// <summary>Decoded Miles AIL Extended MIDI (.XMI) song sequence.</summary>
public class XmiSequence(IReadOnlyList<XmiMidiEvent> events, int totalTicks)
{
    public const int TicksPerSecond = 120;

    /// <summary>Gets all chronologically sorted MIDI events (including synthesized note-offs).</summary>
    public IReadOnlyList<XmiMidiEvent> Events => events;
    /// <summary>Gets the song duration in 120 Hz ticks.</summary>
    public int TotalTicks => totalTicks;
}
