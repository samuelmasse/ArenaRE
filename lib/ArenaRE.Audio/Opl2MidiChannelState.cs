namespace ArenaRE;

/// <summary>Per-channel MIDI controller state used by <see cref="Opl2Synth"/>.</summary>
internal struct Opl2MidiChannelState
{
    internal byte Program;
    internal byte Bank;
    internal byte Volume;
    internal byte Expression;
    internal byte Pan;
    internal float BendSemitones;
    internal bool SustainPedal;
}
