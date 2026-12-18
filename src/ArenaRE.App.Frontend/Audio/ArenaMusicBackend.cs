namespace ArenaRE;

/// <summary>Active music playback engine used by <see cref="AppAudio"/>.</summary>
public enum ArenaMusicBackend
{
    /// <summary>General MIDI synthesizer playback using <c>.XMI</c> sequences.</summary>
    GeneralMidi = 0,

    /// <summary>Hardware-accurate YM3812 OPL2 FM synthesis using <c>.XFM</c> arrangements.</summary>
    Opl2 = 1,
}
