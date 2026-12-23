namespace ArenaRE;

/// <summary>Tracks active Modern UI SFX voice slots to prevent same-sound phasing, clipping, and growl stacking.</summary>
public class ModernSfxVoicePool(int slotCount)
{
    private const double SameVocCooldownSeconds = 0.09;
    private const int MaxSameVocConcurrent = 2;
    private const int MaxCreatureAmbientConcurrent = 2;

    private readonly SlotEntry[] entries = new SlotEntry[slotCount];

    /// <summary>Clears all tracked slot metadata.</summary>
    public void Clear() => entries.AsSpan().Clear();

    /// <summary>
    /// Selects a playback voice for Modern UI SFX while enforcing per-VOC cooldown, creature ambient caps,
    /// and idle-slot preference over active-voice eviction.
    /// </summary>
    public bool TryAcquire(
        AudioVoice?[] voices,
        string upperVoc,
        int dosSoundId,
        double nowSeconds,
        ref int nextSlot,
        [NotNullWhen(true)] out AudioVoice? voice)
    {
        voice = null;
        var isCreatureAmbient = dosSoundId == AppAudio.CreatureAmbientSoundId;

        if (!CheckConcurrencyLimits(voices, upperVoc, isCreatureAmbient, nowSeconds, out var sameVocCount, out var oldestSameSlot))
            return false;

        var chosen = SelectSlot(voices, sameVocCount, oldestSameSlot, nextSlot);

        if (chosen < 0 || voices[chosen] == null)
            return false;

        nextSlot = (chosen + 1) % voices.Length;
        entries[chosen] = new(upperVoc, dosSoundId, nowSeconds);
        voice = voices[chosen]!;
        return true;
    }

    private bool CheckConcurrencyLimits(
        AudioVoice?[] voices,
        string upperVoc,
        bool isCreatureAmbient,
        double nowSeconds,
        out int sameVocCount,
        out int oldestSameSlot)
    {
        sameVocCount = 0;
        oldestSameSlot = -1;
        var oldestSameTime = double.PositiveInfinity;
        var activeCreatureAmbients = 0;

        for (var i = 0; i < voices.Length && i < entries.Length; i++)
        {
            var candidate = voices[i];

            if (candidate == null || !candidate.IsPlaying)
                continue;

            var entry = entries[i];

            if (isCreatureAmbient && entry.DosSoundId == AppAudio.CreatureAmbientSoundId)
            {
                activeCreatureAmbients++;

                if (string.Equals(entry.VocName, upperVoc, StringComparison.Ordinal))
                    return false;
            }

            if (!string.Equals(entry.VocName, upperVoc, StringComparison.Ordinal))
                continue;

            if (nowSeconds - entry.StartedAtSeconds < SameVocCooldownSeconds)
                return false;

            sameVocCount++;

            if (entry.StartedAtSeconds < oldestSameTime)
            {
                oldestSameTime = entry.StartedAtSeconds;
                oldestSameSlot = i;
            }
        }

        return !isCreatureAmbient || activeCreatureAmbients < MaxCreatureAmbientConcurrent;
    }

    private static int SelectSlot(AudioVoice?[] voices, int sameVocCount, int oldestSameSlot, int nextSlot)
    {
        if (sameVocCount >= MaxSameVocConcurrent && oldestSameSlot >= 0)
            return oldestSameSlot;

        var count = voices.Length;

        if (count == 0)
            return -1;

        var start = ((nextSlot % count) + count) % count;

        for (var offset = 0; offset < count; offset++)
        {
            var idx = (start + offset) % count;

            if (voices[idx] != null && !voices[idx]!.IsPlaying)
                return idx;
        }

        return start;
    }

    private readonly record struct SlotEntry(string VocName, int DosSoundId, double StartedAtSeconds);
}
