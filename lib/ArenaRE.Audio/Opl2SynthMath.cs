namespace ArenaRE;

/// <summary>Attenuation curves, pitch math, DC blocking, and soft limiting helpers for <see cref="Opl2Synth"/>.</summary>
internal static class Opl2SynthMath
{
    private static readonly byte[] VolumeTable =
    [
        0, 1, 3, 5, 6, 8, 10, 11,
        13, 14, 16, 17, 19, 20, 22, 23,
        25, 26, 27, 29, 30, 32, 33, 34,
        36, 37, 39, 41, 43, 45, 47, 49,
        50, 52, 54, 55, 57, 59, 60, 61,
        63, 64, 66, 67, 68, 69, 71, 72,
        73, 74, 75, 76, 77, 79, 80, 81,
        82, 83, 84, 84, 85, 86, 87, 88,
        89, 90, 91, 92, 92, 93, 94, 95,
        96, 96, 97, 98, 99, 99, 100, 101,
        101, 102, 103, 103, 104, 105, 105, 106,
        107, 107, 108, 109, 109, 110, 110, 111,
        112, 112, 113, 113, 114, 114, 115, 115,
        116, 117, 117, 118, 118, 119, 119, 120,
        120, 121, 121, 122, 122, 123, 123, 123,
        124, 124, 125, 125, 126, 126, 127, 127,
    ];

    internal static (int CarTl, int ModTl) ComputeLevels(
        int chVolume,
        int chExpression,
        byte velocity,
        int carBaseTl,
        int modBaseTl,
        bool additive)
    {
        var chVol = (chVolume * chExpression) / 127;
        var vel = Math.Clamp((int)velocity, 0, 127);
        var combined = (Math.Clamp(chVol, 0, 127) * vel) >> 7;

        if (combined <= 0)
            return (63, additive ? 63 : modBaseTl);

        // Miles AIL2 OPL2 attenuation curve: maps MIDI volume*velocity across 0..32 TL steps (0..-24 dB).
        var volCurve = VolumeTable[Math.Clamp(combined, 0, 127)];
        var attenSteps = (127 - volCurve) >> 2;
        var carTl = Math.Clamp(carBaseTl + attenSteps, 0, 63);

        if (!additive)
            return (carTl, modBaseTl);

        return (carTl, Math.Clamp(modBaseTl + attenSteps, 0, 63));
    }

    internal static (int FNum, int Block) ComputeConcertPitch(int note, float bendSemitones)
    {
        var hz = 440.0 * Math.Pow(2.0, (note + bendSemitones - 69.0) / 12.0);
        var block = 0;

        while (block < 7)
        {
            var fnumCandidate = hz * (1 << (20 - block)) / Opl2Channel.HardwareSampleRate;

            if (fnumCandidate < 1024.0)
                return ((int)Math.Clamp(Math.Round(fnumCandidate), 0, 1023), block);

            block++;
        }

        var topFnum = hz * (1 << (20 - 7)) / Opl2Channel.HardwareSampleRate;
        return ((int)Math.Clamp(Math.Round(topFnum), 0, 1023), 7);
    }

    internal static float SoftLimit(float x)
    {
        var a = MathF.Abs(x);

        if (a <= 0.85f)
            return x;

        var excess = (a - 0.85f) / 0.15f;
        var limited = 0.85f + 0.15f * MathF.Tanh(excess);
        return x < 0f ? -limited : limited;
    }

    internal static float StepDcBlocker(ref float prevX, ref float prevY, float x)
    {
        var y = x - prevX + 0.995f * prevY;
        prevX = x;
        prevY = y;
        return y;
    }

    internal static int ComputeEffectiveNote(bool isPerc, OplTimbre timbre, byte midiNote)
    {
        var note = isPerc && timbre.Transpose > 0 ? timbre.Transpose : midiNote + (sbyte)timbre.Transpose;

        while (note < 0)
            note += 12;

        while (note > 127)
            note -= 12;

        return note;
    }

    internal static int AllocateVoice(ReadOnlySpan<Opl2VoiceBinding> bindings)
    {
        for (var i = 0; i < bindings.Length; i++)
        {
            if (!bindings[i].Active)
                return i;
        }

        var best = 0;
        var bestScore = int.MaxValue;

        for (var i = 0; i < bindings.Length; i++)
        {
            var score = bindings[i].Age - (bindings[i].Released ? 1_000_000 : 0);

            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }

        return best;
    }
}
