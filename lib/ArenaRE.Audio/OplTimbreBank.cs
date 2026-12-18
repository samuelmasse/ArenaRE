namespace ArenaRE;

/// <summary>Miles Sound System Global Timbre Library (.OPL) patch lookup table.</summary>
public class OplTimbreBank(
    Dictionary<int, OplTimbre> melodic,
    Dictionary<int, OplTimbre> percussion,
    Dictionary<int, OplTimbre> altMelodic)
{
    /// <summary>Gets total melodic patches loaded from bank 0 of SAMPLE.OPL.</summary>
    public int MelodicCount => melodic.Count;
    /// <summary>Gets total percussion patches loaded from bank 127 of SAMPLE.OPL.</summary>
    public int PercussionCount => percussion.Count;
    /// <summary>Gets total alternate bank 1 melodic patches loaded from SAMPLE.OPL.</summary>
    public int AltMelodicCount => altMelodic.Count;

    /// <summary>Creates a bank without alternate bank-1 melodic patches.</summary>
    public OplTimbreBank(Dictionary<int, OplTimbre> melodic, Dictionary<int, OplTimbre> percussion)
        : this(melodic, percussion, []) { }

    /// <summary>Parses a Miles Global Timbre Library (SAMPLE.OPL) byte buffer.</summary>
    public static OplTimbreBank Parse(ReadOnlySpan<byte> data)
    {
        var mel = new Dictionary<int, OplTimbre>();
        var alt = new Dictionary<int, OplTimbre>();
        var perc = new Dictionary<int, OplTimbre>();
        var cursor = 0;

        while (cursor + 6 <= data.Length)
        {
            var patch = data[cursor];
            var bank = data[cursor + 1];

            if (patch == 0xFF && bank == 0xFF)
                break;

            var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(cursor + 2, 4));
            cursor += 6;

            if (offset < 0 || offset + 14 > data.Length)
                continue;

            var timbre = ReadTimbre(data.Slice(offset, 14));

            if (bank == 127)
                perc[patch] = timbre;
            else if (bank == 1)
                alt[patch] = timbre;
            else if (bank == 0)
                mel[patch] = timbre;
        }

        return new(mel, perc, alt);
    }

    /// <summary>Looks up a bank-0 melodic patch (0..127) or defaults to <see cref="OplTimbre.DefaultMelodic"/>.</summary>
    public OplTimbre GetMelodic(int program) => GetMelodic(program, 0);

    /// <summary>Looks up a melodic patch (0..127) in <paramref name="bank"/>, falling back to bank 0 then default.</summary>
    public OplTimbre GetMelodic(int program, int bank)
    {
        var idx = program & 0x7F;

        if (bank == 1 && altMelodic.TryGetValue(idx, out var alt))
            return alt;

        return melodic.TryGetValue(idx, out var t) ? t : OplTimbre.DefaultMelodic;
    }

    /// <summary>Looks up a percussion note patch (0..127) or defaults to <see cref="OplTimbre.DefaultPercussion"/>.</summary>
    public OplTimbre GetPercussion(int note) =>
        percussion.TryGetValue(note & 0x7F, out var t) ? t : OplTimbre.DefaultPercussion;

    private static OplTimbre ReadTimbre(ReadOnlySpan<byte> rec) => new(
        rec[2],
        new(rec[3], rec[4], rec[5], rec[6], (byte)(rec[7] & 3)),
        new(rec[9], rec[10], rec[11], rec[12], (byte)(rec[13] & 3)),
        rec[8]);
}
