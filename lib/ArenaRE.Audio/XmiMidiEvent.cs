namespace ArenaRE;

/// <summary>Single scheduled MIDI event inside a decoded Miles AIL .XMI sequence (120 Hz ticks).</summary>
public readonly record struct XmiMidiEvent(int Tick, byte Status, byte Data1, byte Data2);
