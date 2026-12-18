namespace ArenaRE;

/// <summary>Single 2-operator YM3812 OPL2 FM timbre parsed from Miles Global Timbre Library (.OPL / .BNK).</summary>
public readonly record struct OplTimbre(
    byte Transpose,
    OplOperatorParams Modulator,
    OplOperatorParams Carrier,
    byte FeedbackConn)
{
    /// <summary>Gets a warm general-purpose OPL2 brass/strings default timbre.</summary>
    public static readonly OplTimbre DefaultMelodic = new(
        0,
        new(0x21, 0x18, 0xA4, 0x35, 0),
        new(0x21, 0x04, 0xB3, 0x26, 0),
        0x06);

    /// <summary>Gets a crisp percussive noise-like OPL2 drum timbre.</summary>
    public static readonly OplTimbre DefaultPercussion = new(
        48,
        new(0x03, 0x00, 0xF8, 0x18, 1),
        new(0x01, 0x00, 0xF6, 0x16, 2),
        0x0E);
}
