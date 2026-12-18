namespace ArenaRE;

/// <summary>Binary codec for the 288-byte (0x0120) DOS SAVEENGN active spell duration and strength timer block.</summary>
internal static class LevelSaveSpellTimerCodec
{
    private const int TimerBlockStride = 0x40;

    /// <summary>Serializes player and creature timed spell durations/strengths into the 288-byte SAVEENGN timer block.</summary>
    public static void WriteSpellTimers(LevelMagicState magicState, LevelActorSlotIndex actorSlots, Span<byte> dst)
    {
        dst[..DosSaveCodec.SpellTimerBlockBytes].Clear();
        WriteTimerSlice(magicState.PlayerTimers.TimedDurations, magicState.PlayerTimers.TimedStrengths, dst, 0);

        for (var c = 0; c < DosActorSlotRecord.CreatureSlotCount; c++)
        {
            var baseOff = (c + 1) * TimerBlockStride;

            if (baseOff >= dst.Length)
                break;

            var ent = actorSlots[DosActorSlotRecord.TownsfolkSlotCount + c];

            if (!ent.IsAlive || !ent.HasActorMagic)
                continue;

            var timers = ent.ActorMagic.Timers;
            WriteTimerSlice(timers.TimedDurations, timers.TimedStrengths, dst, baseOff);
        }
    }

    /// <summary>Restores player and creature timed spell durations/strengths from the 288-byte SAVEENGN timer block.</summary>
    public static void ReadSpellTimers(
        ReadOnlySpan<byte> src,
        LevelMagicTimedFlags timedFlags,
        LevelMagicTargetAccess magicTargets,
        LevelActorSlotIndex actorSlots)
    {
        if (src.Length < TimerBlockStride)
            return;

        Span<ushort> durations = stackalloc ushort[LevelMagicConstants.TimedFlagBitCount];
        Span<ushort> strengths = stackalloc ushort[LevelMagicConstants.TimedFlagBitCount];
        ReadTimerSlice(src, 0, durations, strengths);
        timedFlags.RestorePlayerTimedState(durations, strengths);

        for (var c = 0; c < DosActorSlotRecord.CreatureSlotCount; c++)
        {
            var baseOff = (c + 1) * TimerBlockStride;

            if (baseOff >= src.Length)
                break;

            var ent = actorSlots[DosActorSlotRecord.TownsfolkSlotCount + c];

            if (!ent.IsAlive)
                continue;

            ReadTimerSlice(src, baseOff, durations, strengths);

            if (!HasAnyNonZero(durations, strengths))
                continue;

            var rec = magicTargets.GetOrCreateCreatureRecord(ent);
            durations.CopyTo(rec.Timers.TimedDurations);
            strengths.CopyTo(rec.Timers.TimedStrengths);
        }
    }

    private static bool HasAnyNonZero(ReadOnlySpan<ushort> durations, ReadOnlySpan<ushort> strengths)
    {
        for (var b = 0; b < LevelMagicConstants.TimedFlagBitCount; b++)
        {
            if (durations[b] != 0 || strengths[b] != 0)
                return true;
        }

        return false;
    }

    private static void WriteTimerSlice(ushort[] durations, ushort[] strengths, Span<byte> dst, int baseOff)
    {
        for (var b = 0; b < LevelMagicConstants.TimedFlagBitCount; b++)
        {
            var off = baseOff + b * 4;

            if (off + 4 > dst.Length)
                return;

            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(off, 2), durations[b]);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(off + 2, 2), strengths[b]);
        }
    }

    private static void ReadTimerSlice(ReadOnlySpan<byte> src, int baseOff, Span<ushort> durations, Span<ushort> strengths)
    {
        durations.Clear();
        strengths.Clear();

        for (var b = 0; b < LevelMagicConstants.TimedFlagBitCount; b++)
        {
            var off = baseOff + b * 4;

            if (off + 4 > src.Length)
                return;

            durations[b] = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(off, 2));
            strengths[b] = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(off + 2, 2));
        }
    }
}
