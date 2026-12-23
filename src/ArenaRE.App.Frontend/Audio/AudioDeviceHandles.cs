namespace ArenaRE;

/// <summary>Active audio backend handles owned by <see cref="AppAudioDevice"/>.</summary>
public struct AudioDeviceHandles
{
    public AudioMixer? Mixer;
    public AudioBus? SfxBus;
    public AudioBus? MusicBus;
    public AudioVoice? MusicVoice;
    public AudioVoice? SpeechVoice;
    public AudioVoice? FootstepVoice;
    public WinMmMidiPlayer? MidiPlayer;
    public OplTimbreBank? TimbreBank;
}
