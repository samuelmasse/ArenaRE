namespace ArenaRE;

/// <summary>Voice slot assignment metadata used by <see cref="Opl2Synth"/>.</summary>
internal struct Opl2VoiceBinding
{
    internal bool Active;
    internal bool Released;
    internal bool SustainHeld;
    internal bool FixedPitch;
    internal byte Channel;
    internal byte MidiNote;
    internal int Age;
}
