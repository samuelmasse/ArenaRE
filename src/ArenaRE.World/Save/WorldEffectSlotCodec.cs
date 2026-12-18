namespace ArenaRE;

/// <summary>Binary serializer converting <see cref="ActiveEffectSlot"/> to and from classic 60-byte save slot records.</summary>
public static class WorldEffectSlotCodec
{
    private const byte SnapshotMarkerMask = 0xCC;

    /// <summary>Populates <paramref name="slot"/> from a 60-byte classic save effect buffer.</summary>
    public static void ReadFromBytes(ActiveEffectSlot slot, ReadOnlySpan<byte> raw)
    {
        slot.Clear();

        if (raw.Length < ActiveEffectSlot.SerializedSlotBytes)
            return;

        var stateByte = raw[0x3B];
        var kindByte = raw[0x3A];

        if (stateByte == ActiveEffectSlot.FreeSentinel)
            return;

        slot.Identity.IsActive = true;
        slot.Identity.Phase = stateByte;
        slot.Identity.EffectKind = kindByte;
        slot.Identity.DiseaseId = kindByte >= ActiveEffectSlot.FirstDiseaseKind
            ? kindByte - ActiveEffectSlot.FirstDiseaseKind
            : -1;

        ReadTimingAndDeltas(slot, raw);
        ReadTargetAndSnapshot(slot, raw);
    }

    /// <summary>Writes <paramref name="slot"/> into a 60-byte classic save effect buffer.</summary>
    public static void WriteToBytes(ActiveEffectSlot slot, Span<byte> dst)
    {
        dst[..ActiveEffectSlot.SerializedSlotBytes].Clear();

        if (!slot.Identity.IsActive)
        {
            dst[0x3A] = ActiveEffectSlot.FreeSentinel;
            dst[0x3B] = ActiveEffectSlot.FreeSentinel;
            return;
        }

        WriteTimingAndDeltas(slot, dst);
        WriteTargetAndSnapshot(slot, dst);
    }

    private static void ReadTimingAndDeltas(ActiveEffectSlot slot, ReadOnlySpan<byte> raw)
    {
        var timing = slot.Timing;
        timing.TimerMinutes = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x00, 2));
        timing.RemainingTicks = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x02, 2));
        timing.DurationMinutes = timing.RemainingTicks;
        timing.PeriodMinutes = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x04, 2));

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            slot.PhaseA.AttrDeltas[i] = (sbyte)raw[0x06 + i];

        slot.PhaseA.HpDelta = BinaryPrimitives.ReadInt16LittleEndian(raw.Slice(0x0E, 2));
        slot.PhaseA.SpDelta = BinaryPrimitives.ReadInt16LittleEndian(raw.Slice(0x10, 2));
        slot.PhaseA.FatigueDelta = BinaryPrimitives.ReadInt16LittleEndian(raw.Slice(0x12, 2));

        timing.PhaseBTimerMinutes = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x14, 2));
        timing.PhaseBModeOrLeft = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x16, 2));
        timing.PhaseBPeriodMinutes = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x18, 2));

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            slot.PhaseB.AttrDeltas[i] = (sbyte)raw[0x1A + i];

        slot.PhaseB.HpDelta = BinaryPrimitives.ReadInt16LittleEndian(raw.Slice(0x22, 2));
        slot.PhaseB.SpDelta = BinaryPrimitives.ReadInt16LittleEndian(raw.Slice(0x24, 2));
        slot.PhaseB.FatigueDelta = BinaryPrimitives.ReadInt16LittleEndian(raw.Slice(0x26, 2));
    }

    private static void ReadTargetAndSnapshot(ActiveEffectSlot slot, ReadOnlySpan<byte> raw)
    {
        var targetOff = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x28, 2));
        var targetSeg = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x2A, 2));
        slot.Target = new(targetOff, targetSeg);

        raw.Slice(0x2C, WorldPlayer.AttributeCount).CopyTo(slot.Snapshot.BaseAttrSnapshots);
        slot.Snapshot.Hp = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x34, 2));
        slot.Snapshot.Sp = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x36, 2));
        slot.Snapshot.Fatigue = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(0x38, 2));
    }

    private static void WriteTimingAndDeltas(ActiveEffectSlot slot, Span<byte> dst)
    {
        var timing = slot.Timing;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x00, 2), (ushort)Math.Clamp(timing.TimerMinutes, 0, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x02, 2), (ushort)Math.Clamp(timing.RemainingTicks, 0, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x04, 2), (ushort)Math.Clamp(timing.PeriodMinutes, 0, ushort.MaxValue));

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            dst[0x06 + i] = (byte)slot.PhaseA.AttrDeltas[i];

        BinaryPrimitives.WriteInt16LittleEndian(dst.Slice(0x0E, 2), slot.PhaseA.HpDelta);
        BinaryPrimitives.WriteInt16LittleEndian(dst.Slice(0x10, 2), slot.PhaseA.SpDelta);
        BinaryPrimitives.WriteInt16LittleEndian(dst.Slice(0x12, 2), slot.PhaseA.FatigueDelta);

        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x14, 2), (ushort)Math.Clamp(timing.PhaseBTimerMinutes, 0, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x16, 2), timing.PhaseBModeOrLeft);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x18, 2), (ushort)Math.Clamp(timing.PhaseBPeriodMinutes, 0, ushort.MaxValue));

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            dst[0x1A + i] = (byte)slot.PhaseB.AttrDeltas[i];

        BinaryPrimitives.WriteInt16LittleEndian(dst.Slice(0x22, 2), slot.PhaseB.HpDelta);
        BinaryPrimitives.WriteInt16LittleEndian(dst.Slice(0x24, 2), slot.PhaseB.SpDelta);
        BinaryPrimitives.WriteInt16LittleEndian(dst.Slice(0x26, 2), slot.PhaseB.FatigueDelta);
    }

    private static void WriteTargetAndSnapshot(ActiveEffectSlot slot, Span<byte> dst)
    {
        var targetOff = slot.Target.Offset == 0 ? ActiveEffectSlot.PlayerTargetOffset : slot.Target.Offset;
        var targetSeg = slot.Target.Segment == 0 ? ActiveEffectSlot.PlayerTargetSegment : slot.Target.Segment;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x28, 2), targetOff);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x2A, 2), targetSeg);

        slot.Snapshot.BaseAttrSnapshots.CopyTo(dst.Slice(0x2C, WorldPlayer.AttributeCount));
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x34, 2), slot.Snapshot.Hp);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x36, 2), slot.Snapshot.Sp);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x38, 2), (ushort)(slot.Snapshot.Fatigue | SnapshotMarkerMask));
        dst[0x39] = 1;
        dst[0x3A] = slot.Identity.DiseaseId >= 0
            ? (byte)(ActiveEffectSlot.FirstDiseaseKind + slot.Identity.DiseaseId)
            : slot.Identity.EffectKind;
        dst[0x3B] = slot.Identity.Phase == ActiveEffectSlot.FreeSentinel ? (byte)0 : slot.Identity.Phase;
    }
}
